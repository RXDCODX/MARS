using System.Diagnostics.CodeAnalysis;
using MARS.MediaStorage.Application.Alerts;
using MARS.MediaStorage.Application.Downloads;
using MARS.MediaStorage.Application.Git;
using MARS.MediaStorage.Application.Media;
using MARS.MediaStorage.Application.RandomMemes;
using MARS.MediaStorage.Application.Storage;
using MARS.MediaStorage.Application.YouTubeCache;
using MARS.MediaStorage.Host.Hubs;
using MARS.MediaStorage.Host.Services;
using MARS.MediaStorage.Infrastructure.Git;
using MARS.MediaStorage.Infrastructure.Media;
using MARS.MediaStorage.Infrastructure.Media.Downloads;
using MARS.MediaStorage.Infrastructure.Media.YouTube;
using MARS.MediaStorage.Infrastructure.Postgres.Alerts;
using MARS.MediaStorage.Infrastructure.Postgres.Data;
using MARS.MediaStorage.Infrastructure.Postgres.Downloads;
using MARS.MediaStorage.Infrastructure.Postgres.RandomMemes;
using MARS.MediaStorage.Infrastructure.Postgres.Storage;
using MARS.MediaStorage.Infrastructure.Postgres.YouTubeCache;
using MARS.MediaStorage.Infrastructure.Telegram;
using MARS.MediaStorage.Presentation.Storage;
using MARS.MediaStorage.Presentation.Storage.Pages.Storage;
using MARS.MediaStorage.Presentation.Storage.Services;
using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Hosting.Extensions;
using MARS.Platform.Infrastructure.Http.MediaArtifact;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Platform.Infrastructure.SoundCloud;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Contracts.Telegram;
using MARS.Shared.Kernel.Observability;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Telegram.Bot;

namespace MARS.MediaStorage.Host;

[ExcludeFromCodeCoverage]
public class Program
{
    private static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.AddMarsDefaults("MARS.MediaStorage", "MediaStorageDb");

        // Ключи Data Protection шифруют antiforgery-токены Razor Pages: скрытые
        // поля форм загрузки, удаления, перемещения и cookie
        // `.AspNetCore.Antiforgery.*`. Дефолтный key ring лежит в домашнем
        // каталоге процесса внутри контейнера и исчезает при каждом его
        // пересоздании: старые cookie и уже отрисованные формы перестают
        // расшифровываться («The key {…} was not found in the key ring»), а POST
        // из них отклоняется с 400. Поэтому каталог задаётся явно и монтируется
        // именованным volume в compose.
        //
        // Класть ключи внутрь wwwroot нельзя: это bind mount Git-репозитория
        // медиа, и ключи попали бы в репозиторий, в коммиты и в публичную
        // раздачу статики.
        var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"];
        if (!string.IsNullOrWhiteSpace(dataProtectionKeysPath))
        {
            var dataProtectionKeysDirectory = new DirectoryInfo(dataProtectionKeysPath);
            // Недоступный или неверно смонтированный каталог — фатальная ошибка
            // старта, как и неверный bind mount wwwroot: иначе antiforgery молча
            // уходил бы в эфемерный ring и ломал формы после каждого деплоя.
            dataProtectionKeysDirectory.Create();
            builder
                .Services.AddDataProtection()
                .SetApplicationName("MARS.MediaStorage")
                .PersistKeysToFileSystem(dataProtectionKeysDirectory);
        }

        builder.AddMarsGrpcHosting();
        builder.Services.AddMarsGrpcClient();
        builder.AddMarsWolverine("MARS.MediaStorage", typeof(Program).Assembly);
        builder.Services.AddMarsSignalR();
        // Razor Pages компилируются Razor SDK. В dev Compose нет наблюдения за
        // файлами: изменения .cshtml применяются после пересоздания контейнера,
        // в IDE Hot Reload остаётся доступен. Не подключать
        // AddRazorRuntimeCompilation: в .NET 10 этот механизм obsolete и
        // отключает Hot Reload.
        builder.Services.AddRazorPages().AddApplicationPart(typeof(IndexModel).Assembly);
        builder.Services.AddMemoryCache();

        // Проверяем корень wwwroot до запуска любых фоновых обработчиков: при
        // неверном bind mount приложение должно завершиться, не трогая файлы.
        builder.Services.AddSingleton<MediaGitInitializer>();

        // DbContext
        builder.Services.AddMarsDbContext<MediaStorageDbContext>(
            builder.Configuration,
            "mediastorage",
            "MediaStorageDb"
        );

        // Media services
        builder.Services.AddScoped<IMediaFileStorageService, WebRootMediaFileStorageService>();

        // Инспектор, transcoder и подготовка мема уходят в фон MemeMediaTranscodeWorker,
        // то есть в синглтон, поэтому и сами они — синглтоны. Все три stateless:
        // полей нет, работа с файлами идемпотентна через кэш. С scoped здесь
        // ValidateScopes роняет контейнер в Development.
        builder.Services.AddSingleton<IMediaInspector, FfprobeMediaInspector>();
        builder.Services.AddSingleton<IMediaEncoder, FfmpegMediaEncoder>();
        builder.Services.AddSingleton<IMediaTranscoder, MediaTranscoder>();

        // Отчёт о перекодировании уходит в Telegram. Клиент регистрируется
        // только когда задан токен, поэтому воркер получает nullable-мессенджер:
        // без Telegram перекодирование всё равно работает.
        builder.Services.AddMarsTelegramOptions(builder.Configuration);

        var telegramBotToken = builder.Configuration.ResolveTelegramBotToken();

        if (!string.IsNullOrEmpty(telegramBotToken))
        {
            builder.Services.AddSingleton<ITelegramBotClient>(
                new TelegramBotClient(telegramBotToken)
            );
            builder.Services.AddSingleton<ITelegramAdminMessenger, TelegramAdminMessenger>();
        }
        else
        {
            // Без токена мессенджер тоже должен быть зарегистрирован: иначе
            // ActivatorUtilities не сможет собрать MemeMediaTranscodeWorker и хост
            // упадёт на старте. Nullable-аннотация в конструкторе для контейнера
            // не значит ничего.
            builder.Services.AddSingleton<ITelegramAdminMessenger, NullTelegramAdminMessenger>();
        }

        // Перекодирование мемов (AD13). Живёт здесь, а не в MARS.TwitchCore:
        // таблицы MemeOrder и Alerts принадлежат хранилищу, и ffmpeg тоже его.
        builder.Services.AddSingleton<MemeMediaPreparationService>();

        // Журнал конвертаций для суточного дайджеста. Singleton по той же
        // причине, что и остальные фоновые зависимости: контекст создаётся
        // фабрикой на вызов.
        builder.Services.AddSingleton<
            IMemeTranscodeDigestRepository,
            MemeTranscodeDigestRepository
        >();

        builder.Services.AddMediaArtifactDownloader();
        builder.Services.AddScoped<IMediaDownloadJobRepository, MediaDownloadJobRepository>();
        builder.Services.AddScoped<IMediaDownloadJobService, MediaDownloadJobService>();
        builder.Services.AddYtDlpYouTube();

        // Предварительный RAM-кеш YouTube. Медиа живёт только в managed-куче:
        // ни диск, ни Redis не участвуют. Статусы — в PostgreSQL.
        builder.Services.Configure<YouTubeCacheOptions>(
            builder.Configuration.GetSection(YouTubeCacheOptions.SectionName)
        );
        builder.Services.AddSingleton<YouTubeMediaCacheStore>();
        builder.Services.AddSingleton<IYouTubeMediaCacheRepository, YouTubeMediaCacheRepository>();
        builder.Services.AddSingleton<YouTubeMediaCacheService>();
        builder.Services.AddSingleton<IYouTubeMediaCache>(provider =>
            provider.GetRequiredService<YouTubeMediaCacheService>()
        );
        builder.Services.AddSingleton<YouTubeMediaCachePrefetchService>();
        builder.Services.AddSingleton<IYouTubeMediaCachePrefetcher>(provider =>
            provider.GetRequiredService<YouTubeMediaCachePrefetchService>()
        );
        builder.Services.AddHostedService(provider =>
            provider.GetRequiredService<YouTubeMediaCachePrefetchService>()
        );

        builder.Services.AddSingleton<ISoundCloudApi, SoundCloudApi>();
        builder.Services.AddSingleton<IMediaDownloadJobProcessor, MediaDownloadJobProcessor>();
        builder.Services.AddHttpClient<
            DirectHttpMediaSourceDownloader,
            DirectHttpMediaSourceDownloader
        >(client =>
        {
            client.Timeout = TimeSpan.FromMinutes(10);
        });
        builder.Services.AddSingleton<IRandomMemePlaybackService, RandomMemePlaybackService>();
        builder.Services.AddHostedService<MemeMediaTranscodeWorker>();

        // Git-синхронизация wwwroot. Выключена по умолчанию: при Enabled=false
        // никакой commit/push не выполняется. Рабочая копия — WebRootPath,
        // метаданные Git живут рядом с содержимым в обязательном host bind mount.
        builder.Services.Configure<MediaGitOptions>(
            builder.Configuration.GetSection(MediaGitOptions.SectionName)
        );
        // IOptions<T> сам по себе не регистрирует и сам T, а MediaGitInitializer
        // принимает MediaGitOptions напрямую.
        builder.Services.AddSingleton(provider =>
            provider.GetRequiredService<IOptions<MediaGitOptions>>().Value
        );
        builder.Services.AddKeyedSingleton<IMediaGitService>(
            "media-git-inner",
            (provider, _) =>
                new MediaGitService(
                    provider.GetRequiredService<IOptions<MediaGitOptions>>().Value,
                    provider.GetRequiredService<IWebHostEnvironment>().WebRootPath
                )
        );
        // Дорогой Git-статус кэшируется и обновляется в фоне: иначе страница
        // хранилища ждёт обход 4.9 ГБ рабочей копии до рендера.
        builder.Services.AddSingleton<CachedMediaGitStatusService>(
            provider => new CachedMediaGitStatusService(
                provider.GetRequiredKeyedService<IMediaGitService>("media-git-inner"),
                provider.GetRequiredService<TimeProvider>(),
                provider.GetRequiredService<ILogger<CachedMediaGitStatusService>>()
            )
        );
        builder.Services.AddSingleton<IMediaGitService>(provider =>
            provider.GetRequiredService<CachedMediaGitStatusService>()
        );
        builder.Services.AddSingleton<IMediaGitStatusCache>(provider =>
            provider.GetRequiredService<CachedMediaGitStatusService>()
        );
        builder.Services.AddHostedService(provider =>
            provider.GetRequiredService<CachedMediaGitStatusService>()
        );
        // Автофиксация изменений, появившихся в обход API хранилища (кэш
        // перекодирования, ручное копирование, не удавшийся ранее коммит).
        // Вызывается периодической сверкой MediaStorageFileWatcher. Читает
        // Git-статус через декоратор выше, поэтому сверка не запускает
        // дорогой обход рабочей копии на каждый тик.
        builder.Services.AddSingleton<MediaGitAutoCommitter>();
        // Файловое хранилище: индексация wwwroot, мягкое удаление, массовые
        // операции. Метаданные лежат в отдельной таблице MediaEntries, общий
        // контракт алертов MediaInfo не трогаем.
        builder.Services.Configure<MediaStorageOptions>(
            builder.Configuration.GetSection(MediaStorageOptions.SectionName)
        );
        builder.Services.AddSingleton(provider =>
            provider.GetRequiredService<IOptions<MediaStorageOptions>>().Value
        );
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddScoped<IMediaStorageService>(provider => new MediaStorageService(
            provider.GetRequiredService<IDbContextFactory<MediaStorageDbContext>>(),
            provider.GetRequiredService<IWebHostEnvironment>().WebRootPath,
            provider.GetRequiredService<IMediaGitService>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<MediaStorageOptions>().TrashRetention,
            provider.GetRequiredService<MediaStorageOptions>().MaxUploadBytes,
            provider.GetRequiredService<IBusinessActivityLogger>(),
            provider.GetRequiredService<ILogger<MediaStorageService>>()
        ));

        builder.Services.AddSingleton<IMediaDownloadJobRepository, MediaDownloadJobRepository>();
        builder.Services.AddSingleton<IMediaDownloadJobService, MediaDownloadJobService>();
        builder.Services.AddHostedService<MediaDownloadJobWorker>();
        builder.Services.AddScoped<
            IMediaStorageBrowserService,
            FileSystemMediaStorageBrowserService
        >();
        builder.Services.AddSingleton<MediaStorageDirectoryTreeCache>();
        builder.Services.AddHostedService<MediaStorageDirectoryTreeCache>(provider =>
            provider.GetRequiredService<MediaStorageDirectoryTreeCache>()
        );
        builder.Services.AddHostedService<SoftDeletePurgeWorker>();
        builder.Services.AddHostedService<MediaStorageFileWatcher>();
        builder.Services.AddHostedService<MemoryFileSweeper>();

        // Лимиты приёма файлов. Дефолт Kestrel — 30 МБ на запрос, чего не
        // хватает: в хранилище лежат файлы по 63 МБ, и загрузка такого файла
        // падала бы с 413. Верхняя граница берётся из настроек, чтобы лимит
        // и проверка в MediaStorageService не расходились.
        var storageOptions = new MediaStorageOptions();
        builder.Configuration.GetSection(MediaStorageOptions.SectionName).Bind(storageOptions);

        var requestLimit = Math.Max(storageOptions.MaxUploadBytes * 2, 200L * 1024 * 1024);

        builder.Services.Configure<FormOptions>(options =>
            options.MultipartBodyLengthLimit = requestLimit
        );

        // RandomMeme service. Сервис и подготовка stateless: контекст создаёт
        // IDbContextFactory (синглтон) на каждый вызов, состояния нет. Оба
        // потребляет MemeMediaTranscodeWorker — фоновая служба, то есть
        // синглтон, и scoped здесь означал бы падение ValidateScopes.
        builder.Services.AddSingleton<IRandomMemeService, RandomMemeService>();

        // Алерты: контроллер работает только с HTTP, сценарии живут здесь.
        builder.Services.AddScoped<IAlertService, AlertService>();

        // Controllers
        builder.Services.AddControllers();

        var app = builder.Build();

        // Проверка обязательного host repository выполняется до миграций БД:
        // при неверном bind mount сервис должен завершиться, ничего не меняя.
        app.Services.GetRequiredService<MediaGitInitializer>()
            .StartAsync(CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        app.UseMarsDefaults();

        // Медиа из wwwroot.
        //
        // wwwroot — обязательный общий bind mount MEDIA_STORAGE_HOST_PATH, куда кладутся файлы оверлея: ролики
        // алертов и звуки в Alerts/. Клиент ссылается на них прямо из разметки
        // (`/Alerts/bell.wav`, `/Alerts/svadba.mp3`, `/Alerts/mute.png`), и без
        // раздачи эти запросы уходили в SPA-заглушку и отдавали index.html:
        // браузер получал 200 с text/html и тихо не играл звук.
        //
        // Маршрут в Gateway при этом узкий — /Alerts/{**remainder}, /miku_monday/{**remainder},
        // /fumos/{**remainder} и /frogs/{**remainder}, — поэтому наружу уходит только
        // папка Alerts и три папки roulette-карточек, а не весь том целиком.
        //
        // Раздача включается всегда, в том числе на пустом томе: каталога может
        // не быть, и тогда ни один файл не отдаётся — это нормальное состояние
        // свежего развёртывания, а не ошибка.
        app.UseStaticFiles();

        // RCL assets (например, storage-ui.css) публикуются через static web
        // assets manifest и не относятся к пользовательскому WebRootPath выше.
        // UseStaticFiles остаётся для файлов media storage из подключённого тома.
        app.MapStaticAssets();

        // CSS и JavaScript страницы хранилища раздаются из embedded-манифеста
        // сборки Presentation.Storage: в контейнере /app/wwwroot перекрыт
        // bind-mount'ом медиа-репозитория, и wwwroot/_content/** до браузера не
        // доходит (страница открывалась без стилей и скриптов).
        app.MapStorageUiAssets();

        app.MapHub<MediaStorageHub>("/hubs/media-storage");
        app.MapControllers();

        app.MapGrpcService<MARS.MediaStorage.Api.Rest.Grpc.MediaStorageGrpcService>()
            .RequireAuthorization(ServiceAuthExtensions.PolicyName);
        app.MapRazorPages();
        app.MapGet("/storage-ui", () => Results.Redirect("/storage-ui/index.html"));

        app.MapGet("/", () => "MARS.MediaStorage is running");

        // Миграции применяются ДО старта хоста: иначе фоновые сервисы успевают
        // обратиться к ещё не созданным таблицам (42P01).
        await app.RunMarsSchemaMigrationsAsync();

        // После рестарта managed-куча пуста: записи, которые в прошлом процессе
        // были готовы или качались, помечаются Evicted, чтобы клиент не получил
        // ссылку на несуществующий файл.
        await app
            .Services.GetRequiredService<IYouTubeMediaCache>()
            .ResetOnStartupAsync(CancellationToken.None);

        await app.RunAsync();
    }
}
