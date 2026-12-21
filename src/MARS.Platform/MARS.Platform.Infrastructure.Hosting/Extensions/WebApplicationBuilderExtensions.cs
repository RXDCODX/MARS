using System.Text.Json.Serialization;
using MARS.Platform.Infrastructure.Development;
using MARS.Platform.Infrastructure.Hosting.HealthChecks;
using MARS.Platform.Infrastructure.Hosting.Middleware;
using MARS.Platform.Infrastructure.Hosting.Swagger;
using MARS.Platform.Infrastructure.Observability.Logging;
using MARS.Platform.Infrastructure.Observability.Logging.Telegram;
using MARS.Platform.Infrastructure.Observability.Telemetry;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Constants.Platform;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;

namespace MARS.Platform.Infrastructure.Hosting.Extensions;

public static class WebApplicationBuilderExtensions
{
    /// <summary>
    /// Стандартная настройка для всех MARS сервисов.
    /// Включает: Serilog, OpenTelemetry, Health Checks, CORS, Swagger, RabbitMQ
    /// </summary>
    /// <param name="serviceName">Имя сервиса для логов, телеметрии и Swagger.</param>
    /// <param name="dbConnectionName">
    /// Имя строки подключения собственной базы сервиса. null у сервисов без базы
    /// (Gateway, Commands, Discord, OBS, TTS) — тогда проверка postgresql не
    /// регистрируется. Значение обязано совпадать с тем, которое передаётся в
    /// AddMarsDbContext: расхождение даёт «зелёный» readiness при недоступной
    /// базе, из которой сервис читает данные.
    /// </param>
    public static WebApplicationBuilder AddMarsDefaults(
        this WebApplicationBuilder builder,
        string serviceName,
        string? dbConnectionName = null
    )
    {
        // Файл окружения стенда: compose его читает, а сервис на хосте (F5) — нет,
        // и секреты из него до сервиса не доходили. Дозаполняет только отсутствующие
        // ключи, поэтому профиль запуска и переменные окружения главнее по
        // построению; в контейнерах боевого стенда не читается вовсе.
        MarsEnvironmentFile.AddIfPresent(
            builder.Configuration,
            builder.Environment.ContentRootPath,
            builder.Environment.IsDevelopment()
        );

        // Журнал в Telegram. Синк один на сервис и создаётся здесь, а не в
        // настройке Serilog: та выполняется при сборке хоста, когда контейнера
        // зависимостей ещё нет, а синку нужен собственный канал gRPC.
        //
        // Синк не использует контейнер: адрес и настройки берутся из
        // конфигурации, а канал создаётся и освобождается самим синком. Иначе
        // поднялся бы второй контейнер одиночных экземпляров, а его
        // экземпляры никто не освободил бы.
        var telegramLogSink = TelegramLogSink.TryCreate(builder.Configuration, serviceName);

        // Logging
        builder.Host.UseSerilog(
            (ctx, lc) => lc.AddMarsLogging(ctx.Configuration, serviceName, telegramLogSink)
        );

        // Единый журнал бизнес-активностей. Имя сервиса нужно и для метки
        // Prometheus-счётчика, поэтому передаётся в конструктор реализации.
        builder.Services.AddSingleton<IBusinessActivityLogger>(sp => new BusinessActivityLogger(
            sp.GetRequiredService<ILogger<BusinessActivityLogger>>(),
            serviceName
        ));
        // Telemetry
        builder.Services.AddMarsTelemetry(builder.Configuration, serviceName);

        // Health Checks
        builder.Services.AddMarsHealthChecks(builder.Configuration, dbConnectionName);

        // Короткий кэш «горячих» эндпоинтов (/metrics, /health*), чтобы одновременные
        // опросы Prometheus/Docker/Admin не выполняли тяжёлую работу повторно.
        builder.Services.AddMemoryCache();
        builder.Services.AddPolledEndpointsCache();

        // RabbitMQ (если настроен)
        var rabbitOptions = RabbitMqConnectionFactory.CreateOptions(builder.Configuration);
        if (!string.IsNullOrEmpty(rabbitOptions.Host))
        {
            builder.Services.AddSingleton(rabbitOptions);

            // Потребители принимают IOptions<RabbitMqOptions>. Без этой привязки
            // IOptions отдавал бы новый пустой экземпляр с дефолтами
            // (localhost/mars/mars), и в Docker каждый консьюмер бесконечно
            // переподключался бы к localhost вместо брокера из compose.
            builder
                .Services.AddOptions<RabbitMqOptions>()
                .Configure<RabbitMqOptions>(
                    (options, configured) =>
                    {
                        options.Host = configured.Host;
                        options.Port = configured.Port;
                        options.UserName = configured.UserName;
                        options.Password = configured.Password;
                        options.PasswordFile = configured.PasswordFile;
                        options.VirtualHost = configured.VirtualHost;
                        options.ManagementUrl = configured.ManagementUrl;
                        options.ReconnectDelayMilliseconds = configured.ReconnectDelayMilliseconds;
                        options.MaxDeliveryAttempts = configured.MaxDeliveryAttempts;
                    }
                );
        }

        // Аутентификация и авторизация защищают внутренние REST-эндпоинты сервисов.
        builder.Services.AddMarsAuthentication(builder.Configuration);

        // CORS
        builder.Services.AddCors(options =>
        {
            options.AddPolicy(
                "CorsPolicy",
                policy => policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()
            );
        });

        // Swagger
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc(
                "v1",
                new Microsoft.OpenApi.OpenApiInfo { Title = serviceName, Version = "v1" }
            );

            // Non-nullable ссылочные типы в схеме обязательны. Без этого все
            // строки и объекты контракта выглядели необязательными, и
            // сгенерированный клиент заставлял UI проверять на undefined поля,
            // которые сервис всегда заполняет. Настройка та же, что у документа
            // hubs: два документа одного сервиса не должны расходиться в
            // трактовке одного и того же типа.
            c.SupportNonNullableReferenceTypes();
            c.NonNullableReferenceTypesAsRequired();

            // Числа, которые сериализатор пишет строкой (см. JsonNumberHandling
            // на DiscordChannelId), должны и в контракте быть строками.
            c.SchemaFilter<NumericStringSchemaFilter>();

            // Несколько типов с одинаковым коротким именем (например,
            // OperationResult в MARS.Shared.Kernel и MARS.Discord.Application.Models)
            // иначе сталкиваются в SchemaRepository. Разрешаем коллизию по полному
            // имени, сохраняя короткое имя для всех остальных типов — так же, как
            // в документе hubs.
            c.UseCollisionAwareSchemaIds();
        });

        // Configuration binding
        builder.Services.Configure<ServiceEndpoints>(
            builder.Configuration.GetSection(ServiceEndpointsConstants.SectionName)
        );

        // Логический ключ сервиса и адреса gRPC. ServiceEndpoints остаётся
        // HTTP-only, чтобы не ломать Swagger-агрегацию Gateway.
        builder.Services.AddSingleton<IServiceIdentity>(
            new ServiceIdentity(serviceName, System.Reflection.Assembly.GetEntryAssembly())
        );
        builder.Services.Configure<GrpcOptions>(
            builder.Configuration.GetSection(GrpcOptionsConstants.SectionName)
        );

        // Перечисления сериализуются именами, а не числами.
        //
        // Клиент сгенерирован из контракта, где все перечисления — строковые:
        // `PlayerStateStateEnum.Playing === "Playing"`, а не 1. Без этого
        // System.Text.Json отдаёт число, и на браузере сравнение
        // `state === PlayerStateStateEnum.Playing` никогда не сходится: плеер не
        // видел бы состояния «играет», а страница команд падала бы на
        // `availablePlatforms.length`, потому что приходит `[4, 2]`, а не имена.
        //
        // Настройка именно здесь, а не в каждом Program.cs: `AddMarsDefaults`
        // зовут все сервисы, и правило, о котором забывают в одном из них,
        // расходится ровно так же, как расходился бы забытый `AddControllers`.
        //
        // Через `Configure<JsonOptions>`, а не через `AddControllers()`: у
        // MARS.Videos365 контроллеров нет вовсе, и добавлять MVC в общих
        // настройках значило бы менять состав сервиса, а не формат ответа.
        //
        // JSON здесь — формат браузерного API. Межсервисные вызовы используют
        // typed Protobuf и gRPC-статусы.
        builder.Services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(options =>
        {
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        });

        // Автостарт инфраструктуры при отладке на хосте. Здесь именно регистрация:
        // шаг вызывается из UseMarsDefaults и не делает ничего, если сервис
        // запущен не в Development или в контейнере (там адреса — имена служб
        // compose, а не localhost).
        builder.Services.AddDevInfrastructure(builder.Configuration);
        builder.Services.AddDevObservability(serviceName);

        // Объявление цели Prometheus для того же хостового запуска. Шаг, а не
        // сервис: имя проекта здесь есть, а IHostEnvironment появится только в
        // UseMarsDefaults. TryAdd, чтобы тонкий тестовый хост мог подставить
        // свою заглушку.
        builder.Services.AddDevObservability(serviceName);

        builder.Configuration.AddEnvironmentVariables();

        return builder;
    }
}
