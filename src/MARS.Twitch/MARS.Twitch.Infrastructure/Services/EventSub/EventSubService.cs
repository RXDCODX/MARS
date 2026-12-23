using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Infrastructure.Extensions;
using MARS.Twitch.Infrastructure.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TwitchLib.Api.Core.Enums;
using TwitchLib.Api.Core.Exceptions;
using TwitchLib.Api.Helix.Models.EventSub;
using TwitchLib.Api.Interfaces;
using TwitchLib.EventSub.Websockets;
using TwitchLib.EventSub.Websockets.Core.EventArgs;
using Timer = System.Timers.Timer;

namespace MARS.Twitch.Infrastructure.Services.EventSub;

[DebuggerNonUserCode]
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class EventSubService(
    ITwitchAPI api,
    ILogger<EventSubService> logger,
    TokenService tokenService,
    IHostApplicationLifetime lifetime,
    EventSubWebsocketClient wsClient
) : BackgroundService
{
    private static readonly Timer EventTimer = new(TimeSpan.FromMinutes(5)) { AutoReset = true };
    private static readonly SemaphoreSlim SemaphoreSlim = new(1);
    private static readonly SemaphoreSlim WebsocketSemaphoreSlim = new(1);
    private static readonly SemaphoreSlim WebsocketConnectSemaphoreSlim = new(1);

    private readonly CancellationToken _cancellationToken = lifetime.ApplicationStopping;
    private volatile bool _firstActivation = true;

    public virtual bool IsWebSocketConnected => !string.IsNullOrWhiteSpace(wsClient.SessionId);

    public async Task UpdateEventSubAsync()
    {
        if (!_firstActivation)
        {
            if (tokenService.Token != null)
            {
                var subs = await GetEventSubsAsync();
                var missing =
                    subs == null
                        ? EventSubSubscriptionPlan.Required.Select(r => r.Type).ToArray()
                        : EventSubSubscriptionPlan.FindMissing(
                            subs.Subscriptions.Select(s => (s.Type, s.Version, s.Status))
                        );

                if (missing.Count == EventSubSubscriptionPlan.Required.Count)
                {
                    await ResubscribeToEventSubAsync();
                }
                else if (missing.Count > 0)
                {
                    await EnsureMissingSubscriptionsAsync(missing);
                }
            }
        }

        if (_firstActivation)
        {
            wsClient.WebsocketConnected += WsClientOnWebsocketConnected;
            wsClient.WebsocketDisconnected += WsClientOnWebsocketDisconnected;
            wsClient.WebsocketReconnected += WsClientOnWebsocketReconnected;
            wsClient.ErrorOccurred += WsClientOnErrorOccurred;

            if (tokenService.Token != null)
            {
                var subs = await GetEventSubsAsync();
                if (subs?.Subscriptions is { Length: > 0 })
                {
                    await DeleteAllSubsAsync();
                }
            }

            _firstActivation = false;
            _ = Task.Factory.StartNew(
                async () =>
                {
                    if (string.IsNullOrWhiteSpace(wsClient.SessionId))
                    {
                        await SafeConnectAsync();
                    }

                    await ResubscribeToEventSubAsync();
                },
                _cancellationToken
            );
        }
    }

    private async Task SafeConnectAsync()
    {
        var lockTaken = false;

        try
        {
            await WebsocketConnectSemaphoreSlim.WaitAsync(_cancellationToken);
            lockTaken = true;

            if (string.IsNullOrWhiteSpace(wsClient.SessionId))
            {
                await wsClient.ConnectAsync();
            }
        }
        catch (InvalidOperationException ex)
            when (ex.Message.Contains("already been started", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning(
                ex,
                "Пропущена дублирующая попытка ConnectAsync: WebSocket уже запускается"
            );
        }
        catch (OperationCanceledException)
        {
            // graceful cancellation
        }
        catch (Exception ex)
        {
            logger.LogException(ex);
        }
        finally
        {
            if (lockTaken)
            {
                WebsocketConnectSemaphoreSlim.Release();
            }
        }
    }

    private async Task WsClientOnWebsocketConnected(object? sender, WebsocketConnectedArgs args)
    {
        await ResubscribeToEventSubAsync();
    }

    private async Task WsClientOnWebsocketDisconnected(object? sender, EventArgs args)
    {
        await TryReconnectWithBackoffAsync();
    }

    private async Task WsClientOnWebsocketReconnected(object? sender, EventArgs args)
    {
        if (tokenService.Token != null)
        {
            await ResubscribeToEventSubAsync();
        }
        await Task.Delay(500, _cancellationToken);
    }

    private async Task WsClientOnErrorOccurred(object? sender, ErrorOccuredArgs args)
    {
        logger.LogException(args.Exception);
        await TryReconnectWithBackoffAsync();
    }

    private async Task TryReconnectWithBackoffAsync()
    {
        var lockTaken = false;

        if (WebsocketSemaphoreSlim.CurrentCount == 0)
        {
            return;
        }

        try
        {
            await WebsocketSemaphoreSlim.WaitAsync(_cancellationToken);
            lockTaken = true;

            var delayMs = 500;
            for (
                var attempt = 0;
                attempt < 5 && !_cancellationToken.IsCancellationRequested;
                attempt++
            )
            {
                try
                {
                    var reconnected = await wsClient.ReconnectAsync();
                    if (reconnected)
                    {
                        break;
                    }
                }
                catch (Exception ex)
                {
                    logger.LogWarning(
                        ex,
                        "WebSocket реконнект не удался (попытка {Attempt})",
                        attempt + 1
                    );
                }

                await Task.Delay(delayMs, _cancellationToken);
                delayMs = Math.Min(delayMs * 2, 8000);
            }
        }
        catch (OperationCanceledException)
        {
            // graceful cancellation
        }
        finally
        {
            if (lockTaken)
            {
                WebsocketSemaphoreSlim.Release();
            }
        }
    }

    private async Task DeleteAllSubsAsync()
    {
        if (tokenService.Token != null)
        {
            var response = await GetEventSubsAsync();
            if (response != null)
            {
                foreach (var subscription in response.Subscriptions)
                {
                    try
                    {
                        await api.Helix.EventSub.DeleteEventSubSubscriptionAsync(
                            subscription.Id,
                            api.Settings.ClientId,
                            tokenService.Token.AccessToken
                        );
                    }
                    catch (HttpRequestException httpEx)
                        when (httpEx.Message.Contains("401")
                            || httpEx.Message.Contains("Unauthorized")
                        )
                    {
                        var refreshed = await HandleUnauthorizedError(
                            $"удаление подписки {subscription.Id}"
                        );
                        if (refreshed)
                        {
                            await api.Helix.EventSub.DeleteEventSubSubscriptionAsync(
                                subscription.Id,
                                api.Settings.ClientId,
                                tokenService.Token.AccessToken
                            );
                        }
                    }
                    catch (HttpRequestException httpEx)
                        when (httpEx.Message.Contains("404") || httpEx.Message.Contains("Not Found")
                        )
                    {
                        logger.LogWarning(
                            "Подписка {SubscriptionId} уже удалена или не существует (404)",
                            subscription.Id
                        );
                    }
                    catch (BadResourceException)
                    {
                        logger.LogWarning(
                            "Подписка {SubscriptionId} недоступна для удаления (BadResourceException)",
                            subscription.Id
                        );
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(
                            ex,
                            "Ошибка при удалении подписки {SubscriptionId}: {ErrorMessage}",
                            subscription.Id,
                            ex.Message
                        );
                    }
                }
            }
        }
    }

    private async Task<bool> EnsureWebSocketConnectedAsync()
    {
        var result = false;
        var lockTaken = false;

        try
        {
            await WebsocketConnectSemaphoreSlim.WaitAsync(_cancellationToken);
            lockTaken = true;

            // ReconnectAsync без ожидающего запроса рвёт живую сессию и открывает
            // новую: подписки, привязанные к старой, умирают. Поэтому переподключаемся
            // только когда соединения действительно нет.
            if (IsWebSocketConnected)
            {
                result = true;
            }
            else
            {
                result = await wsClient.ReconnectAsync();
                if (!result)
                {
                    logger.LogError("Не удалось подключить WebSocket для создания подписок");
                }
            }
        }
        catch (InvalidOperationException ex)
            when (ex.Message.Contains("already been started", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning(
                ex,
                "Пропущена дублирующая попытка ReconnectAsync: WebSocket уже запускается"
            );
            result = !string.IsNullOrWhiteSpace(wsClient.SessionId);
        }
        catch (OperationCanceledException)
        {
            result = false;
        }
        catch (Exception ex)
        {
            logger.LogException(ex);
            result = false;
        }
        finally
        {
            if (lockTaken)
            {
                WebsocketConnectSemaphoreSlim.Release();
            }
        }

        return result;
    }

    private async Task<bool> HandleUnauthorizedError(string operation)
    {
        logger.LogWarning("Получена ошибка 401 при {Operation}. Обновляем токен...", operation);
        bool result;
        if (tokenService.Token != null)
        {
            var refreshResult = await tokenService.RefreshTokenAsync(tokenService.Token);
            if (refreshResult)
            {
                logger.LogInformation("Токен успешно обновлен для {Operation}", operation);
                result = true;
            }
            else
            {
                logger.LogError("Не удалось обновить токен для {Operation}", operation);
                result = false;
            }
        }
        else
        {
            logger.LogError("Отсутствует токен в TokenService для {Operation}", operation);
            result = false;
        }

        return result;
    }

    /// <summary>
    /// Досоздаёт только недостающие типы из каталога, не трогая живые подписки.
    /// Периодический таймер не должен удалять всё и пересоздавать семь подписок
    /// из-за одной пропавшей: это рвёт доставку событий у здоровых подписок.
    /// Исключение — реконнект WebSocket внутри вызова: новая сессия привязывает
    /// к себе все подписки, поэтому после неё выполняется полная переподписка.
    /// </summary>
    private async Task EnsureMissingSubscriptionsAsync(IReadOnlyList<string> missingTypes)
    {
        if (missingTypes.Count == 0)
        {
            return;
        }

        if (SemaphoreSlim.CurrentCount == 0)
        {
            logger.LogWarning(
                "EventSub: досоздание подписок пропущено, предыдущая операция ещё выполняется: {MissingTypes}",
                string.Join(", ", missingTypes)
            );
            return;
        }

        await SemaphoreSlim.WaitAsync(_cancellationToken);
        try
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(tokenService.Token?.AccessToken);

            // Пока ждали семафор, подписки мог пересоздать обработчик WebSocket или
            // событие токена: список перечитывается, иначе устаревшие create дают 409.
            var subs = await GetEventSubsAsync();
            var missing =
                subs == null
                    ? EventSubSubscriptionPlan.Required.Select(r => r.Type).ToArray()
                    : EventSubSubscriptionPlan.FindMissing(
                        subs.Subscriptions.Select(s => (s.Type, s.Version, s.Status))
                    );

            if (missing.Count == 0)
            {
                return;
            }

            var sessionBefore = wsClient.SessionId;
            var wsOk = await EnsureWebSocketConnectedAsync();
            if (!wsOk)
            {
                logger.LogError("Не удалось подключить WebSocket для досоздания подписок EventSub");
                return;
            }

            // Реконнект открывает новую сессию, а все подписки привязаны к старой:
            // досоздание только «недостающих» оставило бы остальные мёртвыми до
            // следующего таймера. Новая сессия => полная переподписка.
            if (!string.Equals(sessionBefore, wsClient.SessionId, StringComparison.Ordinal))
            {
                logger.LogWarning(
                    "EventSub: WebSocket переподключился в новой сессии, пересоздаём все подписки"
                );
                await ResubscribeLockedAsync();
                return;
            }

            foreach (var subscription in EventSubSubscriptionPlan.Required)
            {
                if (!missing.Contains(subscription.Type, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                await SubscribeWithRetryAsync(
                    subscription.Type,
                    subscription.Version,
                    BuildCondition(subscription.Condition),
                    $"создание подписки на {subscription.Type}"
                );
            }
        }
        catch (OperationCanceledException)
        {
            // graceful cancellation
        }
        catch (Exception ex)
        {
            logger.LogException(ex);
        }
        finally
        {
            SemaphoreSlim.Release(1);
        }
    }

    public async Task<string> ResubscribeToEventSubAsync()
    {
        if (SemaphoreSlim.CurrentCount == 0)
        {
            return "Семафор запретил заход";
        }

        await SemaphoreSlim.WaitAsync(_cancellationToken);
        try
        {
            return await ResubscribeLockedAsync();
        }
        finally
        {
            SemaphoreSlim.Release(1);
        }
    }

    /// <summary>
    /// Полная переподписка; вызывается только под взятым <see cref="SemaphoreSlim"/>,
    /// чтобы её можно было выполнить из досоздания подписок после реконнекта.
    /// </summary>
    private async Task<string> ResubscribeLockedAsync()
    {
        var result = string.Empty;
        try
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(tokenService.Token?.AccessToken);
            ArgumentException.ThrowIfNullOrWhiteSpace(tokenService.Token?.RefreshToken);
            await DeleteAllSubsAsync();

            var wsOk = await EnsureWebSocketConnectedAsync();
            if (wsOk)
            {
                foreach (var subscription in EventSubSubscriptionPlan.Required)
                {
                    await SubscribeWithRetryAsync(
                        subscription.Type,
                        subscription.Version,
                        BuildCondition(subscription.Condition),
                        $"создание подписки на {subscription.Type}"
                    );
                }

                // Проверяем итог
                GetEventSubSubscriptionsResponse? response = null;
                try
                {
                    response = await api
                        .Helix.EventSub.GetEventSubSubscriptionsAsync(
                            new GetEventSubSubscriptionsRequest(),
                            api.Settings.ClientId,
                            tokenService.Token!.AccessToken
                        )
                        .ConfigureAwait(false);
                }
                catch (HttpRequestException httpEx)
                    when (httpEx.Message.Contains("401") || httpEx.Message.Contains("Unauthorized"))
                {
                    var refreshed = await HandleUnauthorizedError(
                        "получение списка подписок EventSub"
                    );
                    if (refreshed)
                    {
                        response = await api
                            .Helix.EventSub.GetEventSubSubscriptionsAsync(
                                new GetEventSubSubscriptionsRequest(),
                                api.Settings.ClientId,
                                tokenService.Token!.AccessToken
                            )
                            .ConfigureAwait(false);
                    }
                }

                var missing =
                    response == null
                        ? EventSubSubscriptionPlan.Required.Select(r => r.Type).ToArray()
                        : EventSubSubscriptionPlan.FindMissing(
                            response.Subscriptions.Select(s => (s.Type, s.Version, s.Status))
                        );

                if (missing.Count > 0)
                {
                    logger.LogError(
                        "Не получилось подписать EventSub. Отсутствуют или отключены: {MissingTypes}",
                        string.Join(", ", missing)
                    );
                    result =
                        $"Ошибка: не удалось подписаться на EventSub. Нет подписок: {string.Join(", ", missing)}";
                }
                else
                {
                    var subscriptions = response!
                        .Subscriptions.Select(e => e.Type)
                        .Distinct()
                        .ToArray();
                    var message = string.Join(Environment.NewLine, subscriptions);
                    logger.LogInformation("Подключенные ивенты для твича: {Events}", message);
                    result =
                        $"Реконект EventSub выполнен успешно. Подписки: {string.Join(", ", subscriptions)}";
                }
            }
            else
            {
                result = "Ошибка: не удалось подключить WebSocket для создания подписок";
            }
        }
        catch (Exception ex)
        {
            logger.LogException(ex);
            result = $"Ошибка при реконекте EventSub: {ex.Message}";
        }

        return result;
    }

    private static Dictionary<string, string> BuildCondition(
        EventSubSubscriptionPlan.ConditionKind kind
    ) =>
        kind switch
        {
            EventSubSubscriptionPlan.ConditionKind.Broadcaster => new()
            {
                { "broadcaster_user_id", TwitchConstants.ChannelId },
            },
            EventSubSubscriptionPlan.ConditionKind.RaidToBroadcaster => new()
            {
                { "to_broadcaster_user_id", TwitchConstants.ChannelId },
            },
            EventSubSubscriptionPlan.ConditionKind.BroadcasterAndModerator => new()
            {
                { "broadcaster_user_id", TwitchConstants.ChannelId },
                { "moderator_user_id", TwitchConstants.ChannelId },
            },
            _ => throw new ArgumentOutOfRangeException(
                nameof(kind),
                kind,
                "Неизвестный тип условия EventSub"
            ),
        };

    private async Task SubscribeWithRetryAsync(
        string type,
        string version,
        Dictionary<string, string> condition,
        string operationName
    )
    {
        var canRefreshToken = true;

        while (true)
        {
            try
            {
                await api.Helix.EventSub.CreateEventSubSubscriptionAsync(
                    type,
                    version,
                    condition,
                    EventSubTransportMethod.Websocket,
                    wsClient.SessionId,
                    null,
                    null,
                    null,
                    api.Settings.ClientId,
                    tokenService.Token!.AccessToken
                );
                return;
            }
            catch (HttpRequestException httpEx)
                when (httpEx.Message.Contains("409") || httpEx.Message.Contains("Conflict"))
            {
                // Подписку мог создать обработчик WebSocket, пока мы ждали семафор:
                // уже существующая подписка не повод бросать остальные типы.
                logger.LogInformation(
                    "Подписка {Type} уже существует (409), пропускаем: {Operation}",
                    type,
                    operationName
                );
                return;
            }
            catch (HttpRequestException httpEx)
                when (canRefreshToken
                    && (httpEx.Message.Contains("401") || httpEx.Message.Contains("Unauthorized"))
                )
            {
                canRefreshToken = false;
                if (!await HandleUnauthorizedError(operationName))
                {
                    return;
                }
            }
            catch (HttpRequestException httpEx)
                when (httpEx.Message.Contains("403") || httpEx.Message.Contains("Forbidden"))
            {
                logger.LogError("Ошибка: нет доступа (403) при {Operation}", operationName);
                return;
            }
        }
    }

    public async Task<GetEventSubSubscriptionsResponse?> GetEventSubsAsync()
    {
        GetEventSubSubscriptionsResponse? result = null;
        try
        {
            if (tokenService.Token != null)
            {
                result = await api.Helix.EventSub.GetEventSubSubscriptionsAsync(
                    new GetEventSubSubscriptionsRequest(),
                    api.Settings.ClientId,
                    tokenService.Token.AccessToken
                );
            }
        }
        catch (HttpRequestException httpEx)
            when (httpEx.Message.Contains("401") || httpEx.Message.Contains("Unauthorized"))
        {
            logger.LogWarning(
                "Получена ошибка 401 (Unauthorized) при получении EventSub подписок."
            );
            if (tokenService.Token != null)
            {
                var refreshResult = await tokenService.RefreshTokenAsync(tokenService.Token);
                if (refreshResult)
                {
                    logger.LogInformation("Токен успешно обновлен, повторяем запрос...");
                    result = await api.Helix.EventSub.GetEventSubSubscriptionsAsync(
                        new GetEventSubSubscriptionsRequest(),
                        api.Settings.ClientId,
                        tokenService.Token?.AccessToken
                    );
                }
            }
        }
        catch (HttpRequestException httpEx)
            when (httpEx.Message.Contains("404") || httpEx.Message.Contains("Not Found"))
        {
            logger.LogWarning("EventSub подписки не найдены (404)");
            result = null;
        }
        catch (BadResourceException)
        {
            logger.LogWarning("Ресурс EventSub недоступен (BadResourceException)");
            result = null;
        }
        catch (Exception e)
        {
            logger.LogException(e);
            result = null;
        }

        return result;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        tokenService.TokenAvailable += () => _ = UpdateEventSubAsync();
        var result = Task.CompletedTask;
        lifetime.ApplicationStarted.Register(() =>
        {
            Task.Factory.StartNew(
                async () =>
                {
                    await UpdateEventSubAsync();
                },
                stoppingToken
            );
            EventTimer.Elapsed += EventTimerOnElapsed;
            EventTimer.Start();
        });
        return result;
    }

    private async void EventTimerOnElapsed(object? sender, System.Timers.ElapsedEventArgs e)
    {
        try
        {
            var subs = await GetEventSubsAsync();
            if (subs == null)
            {
                return;
            }

            var missing = EventSubSubscriptionPlan.FindMissing(
                subs.Subscriptions.Select(s => (s.Type, s.Version, s.Status))
            );
            if (missing.Count > 0)
            {
                logger.LogWarning(
                    "EventSub: отсутствуют или отключены обязательные подписки: {MissingTypes}. Досоздаём только их.",
                    string.Join(", ", missing)
                );
                await EnsureMissingSubscriptionsAsync(missing);
            }
        }
        catch (OperationCanceledException)
        {
            // graceful cancellation
        }
        catch (Exception ex)
        {
            logger.LogException(ex);
        }
    }
}
