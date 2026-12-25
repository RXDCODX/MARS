using System.Threading.Tasks;
using Grpc.Core;
using MARS.Alerts.Infrastructure.Overlay;
using MARS.Alerts.Models.Overlay;
using MARS.Alerts.Models.Overlay.Ack;
using MARS.Modules.Alerts.Application.Adhd;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Constants.Alerts;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Contracts.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using SignalRSwaggerGen.Attributes;
using SignalRSwaggerGen.Enums;

namespace MARS.Alerts.Presentation.Overlay.Hubs;

/// <summary>
/// Хаб оверлея. Единственная точка входа для браузера: всё, что раньше
/// доставлялось подпиской gRPC, приходит сюда тем же набором методов.
/// </summary>
/// <remarks>
/// <para>
/// Наследование от <see cref="Hub{T}"/> даёт <c>Clients</c> типизированным:
/// имя метода и его сигнатура берутся из <see cref="IAlertsHub"/>, поэтому
/// опечатка в строке невозможна в принципе.
/// </para>
/// <para>
/// Рассылка раскладки ADHD идёт через <see cref="IHubContext{THub,T}"/>, а не
/// через <c>Clients</c>: контекст подставляется контейнером, поэтому получатели
/// видны в тесте, а не только в живом стенде. Своего состояния у хаба нет
/// намеренно: набор подписчиков и очередь событий живут в SignalR-соединениях
/// процесса, а не в отдельном реле.
/// </para>
/// <para>
/// Клиентские вызовы (вызываемые браузером) живут методами самого хаба, а не
/// в <see cref="IAlertsHub"/>: интерфейс объявляет только направление
/// сервер → клиент, и методы хаба, которых нет в интерфейсе, не попадают в
/// контракт <c>oneof</c>.
/// </para>
/// </remarks>
[SignalRHub("/hubs/overlay", AutoDiscover.MethodsAndParams, tag: "OverlayHub")]
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class AlertsHub(
    ISoundMuteCoordinator soundMuteCoordinator,
    IAdhdLayoutService adhdLayout,
    IHubContext<AlertsHub, IAlertsHub> overlayClients,
    IMarsGrpcClient grpcClient,
    IAckTracker ackTracker,
    ILogger<AlertsHub> logger
) : Hub<IAlertsHub>
{
    /// <summary>
    /// Глушит звук на всех подписанных сервисах одновременно: микшер приложений
    /// (AudioController), TTS и плеер SoundRequest.
    /// </summary>
    /// <remarks>
    /// Метод намеренно без параметров: SignalR не поддерживает необязательные
    /// аргументы, и вызов без аргументов при сигнатуре <c>MuteAll(string[]? = null)</c>
    /// отклонялся протоколом ещё до входа в метод. Исключения микшера
    /// (OBS и его браузерные источники) берутся из конфигурации AudioController.
    /// </remarks>
    public async Task MuteAll()
    {
        await soundMuteCoordinator.MuteAsync();
    }

    /// <summary>
    /// Снимает mute со всех сервисов, которые были заглушены через <see cref="MuteAll"/>.
    /// </summary>
    public async Task UnmuteSessions()
    {
        await soundMuteCoordinator.UnmuteAsync();
    }

    /// <summary>
    /// Отправляет сообщение в чат Twitch от имени стримера (анонсы роллов и
    /// прочие служебные сообщения оверлея). Раньше уходило через gRPC-метод
    /// <c>TwitchMsg</c>, которого на хабе не было — вызов молча падал.
    /// </summary>
    public async Task TwitchMsg(string message, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        await grpcClient.Twitch.SendChatMessageAsync(
            new MARS.Shared.Contracts.Twitch.Control.TwitchChatSendRequest { Message = message },
            cancellationToken
        );
    }

    /// <summary>
    /// Возвращает список доступных треков MikuMonday из MARS.WaifuGacha.
    /// Заменяет мёртвый вызов <c>MikuMondayTracks</c> через SignalR send,
    /// который уходил в пустоту: метода на хабе не было.
    /// </summary>
    public async Task<List<MARS.Shared.Contracts.Models.MikuTrackDto>> MikuMondayTracks(
        CancellationToken cancellationToken = default
    )
    {
        List<MARS.Shared.Contracts.Models.MikuTrackDto>? tracks = null;
        try
        {
            tracks = await grpcClient.WaifuGacha.GetMikuMondayTracksAsync(cancellationToken);
        }
        catch (RpcException ex)
        {
            logger.LogWarning(ex, "Не удалось получить список треков Miku Monday");
            tracks = null;
        }
        return tracks ?? new List<MARS.Shared.Contracts.Models.MikuTrackDto>();
    }

    /// <summary>
    /// Уведомление о использовании трека. Серверная сторона ничего не меняет:
    /// счётчик доступных треков ведёт оверлей (MikuMonday store) локально.
    /// Метод нужен, чтобы вызов не падал с «Method does not exist».
    /// </summary>
    public Task DecrementAvailableMikuTrack() => Task.CompletedTask;

    /// <summary>
    /// Сохраняет раскладку ADHD-экрана и рассылает её остальным оверлеям.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Панель раскладки живёт в браузере, а настройка — в базе этого сервиса.
    /// Пока вызов отсутствовал, панель перерисовывалась из локального состояния,
    /// показывала «сохранил», а после перезагрузки страницы всё возвращалось.
    /// </para>
    /// <para>
    /// Ответ — признак записи, а не переброшенная настройка: вызвавший её уже
    /// видит и так, а <see langword="false"/> говорит панели, что сохранять
    /// было некуда.
    /// </para>
    /// </remarks>
    public async Task<bool> UpdateAdhdConfig(AdhdLayoutConfigDto config)
    {
        var written = await adhdLayout.UpdateAsync(config, Context.ConnectionAborted);

        if (!written.Success || written.Result is null)
        {
            logger.LogWarning(
                "Раскладка ADHD не сохранена: {Error}",
                written.ErrorMessage ?? "неизвестная ошибка"
            );

            return false;
        }

        // Остальные оверлеи получают событие сразу, а не через широковещатель:
        // адресат — SignalR-подключения этого процесса, и лишний переход через
        // очередь реле только откладывал бы перерисовку. Отправитель исключён,
        // как и было у Clients.Others: он уже видит настройку у себя.
        await overlayClients
            .Clients.AllExcept(Context.ConnectionId)
            .AdhdConfig(AdhdConfigPayload.ToEvent(written.Result));

        logger.LogInformation(
            "Раскладка ADHD сохранена и разослана остальным оверлеям ({ConnectionId})",
            Context.ConnectionId
        );

        return true;
    }

    /// <summary>
    /// Отчёт оверлея о проигрывании события, отправленного через
    /// <c>WithAck</c>. Принимается только от designated-подключения:
    /// остальные окна получают то же событие, но их результат не считается
    /// показом в эфире.
    /// </summary>
    /// <param name="correlationId">Идентификатор из конверта события.</param>
    /// <param name="eventName">Имя метода хаба.</param>
    /// <param name="stage">
    /// <c>started</c> — показ начался, <c>played</c> — дошёл до конца,
    /// <c>failed</c> — ошибка или снятие без результата.
    /// </param>
    /// <param name="error">Причина провала для журнала и бизнес-логики.</param>
    public Task ReportAlertPlayback(
        Guid correlationId,
        string eventName,
        string stage,
        string? error = null
    )
    {
        if (!ackTracker.IsPrimaryConnection(Context.ConnectionId))
        {
            logger.LogDebug(
                "Отчёт {Stage} для {CorrelationId} от не-designated подключения {ConnectionId} проигнорирован",
                stage,
                correlationId,
                Context.ConnectionId
            );

            return Task.CompletedTask;
        }

        switch (stage)
        {
            case AlertPlaybackStage.Started:
                ackTracker.Started(correlationId, Context.ConnectionId);
                break;
            case AlertPlaybackStage.Played:
                ackTracker.Completed(correlationId, Context.ConnectionId, true, null);
                break;
            case AlertPlaybackStage.Failed:
                ackTracker.Completed(correlationId, Context.ConnectionId, false, error);
                break;
            default:
                logger.LogWarning(
                    "Неизвестная стадия отчёта {Stage} для {CorrelationId}",
                    stage,
                    correlationId
                );
                break;
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Отдаёт подключившемуся оверлею текущую раскладку.
    /// </summary>
    /// <remarks>
    /// В монолите это был вызов <c>GetCurrentConfig</c> при подписке. Без него
    /// свежезагруженная страница показывает набор виджетов по умолчанию, пока
    /// кто-нибудь не поменяет настройку, — то есть сохранённая раскладка
    /// выглядит потерянной.
    /// </remarks>
    [SignalRHidden]
    public override async Task OnConnectedAsync()
    {
        if (IsPrimaryOverlay())
        {
            ackTracker.RegisterPrimaryConnection(Context.ConnectionId);
        }

        var stored = await adhdLayout.GetAsync(Context.ConnectionAborted);

        if (stored is { Success: true, Result: not null })
        {
            await overlayClients
                .Clients.Client(Context.ConnectionId)
                .AdhdConfig(AdhdConfigPayload.ToEvent(stored.Result));
        }
        else
        {
            logger.LogWarning(
                "Раскладка ADHD не прочитана для подключения {ConnectionId}: {Error}",
                Context.ConnectionId,
                stored?.ErrorMessage ?? "неизвестная ошибка"
            );
        }

        await base.OnConnectedAsync();
    }

    [SignalRHidden]
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        ackTracker.UnregisterPrimaryConnection(Context.ConnectionId);
        ackTracker.AbortConnection(Context.ConnectionId, "primary-disconnected");

        await base.OnDisconnectedAsync(exception);
    }

    private bool IsPrimaryOverlay()
    {
        // В юнит-тестах Features может отсутствовать: это не designated.
        if (Context.Features is null)
        {
            return false;
        }

        var role = Context.GetHttpContext()?.Request.Query["overlayRole"].ToString();

        return string.Equals(role, "primary", StringComparison.OrdinalIgnoreCase);
    }
}
