using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Infrastructure.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TwitchLib.Api.Interfaces;
using TwitchLib.Client.Events;
using TwitchLib.Client.Exceptions;
using TwitchLib.Client.Interfaces;
using TwitchStream = TwitchLib.Api.Helix.Models.Streams.GetStreams.Stream;

namespace MARS.Twitch.Infrastructure.Services.TekkenStreams;

/// <summary>
/// Подключается к чатам русскоязычных теккен-стримов и пересылает их
/// сообщения в Discord.
/// </summary>
/// <remarks>
/// Перенос <c>TekkenStreamsDiscordForwarderService</c> монолита. Разбит на две
/// части: решения вынесены в <see cref="TekkenStreamsSyncPolicy"/> и
/// проверяются тестами, а этот класс делает только I/O — подключение к чатам,
/// запрос Helix и отправку в Discord.
/// <para>
/// Владелец единственного IRC-подключения — MARS.Twitch.Api, поэтому и
/// бо́льшую часть каналов, и пересылку делает он же; MARS.Discord только
/// отправляет сообщение в канал.
/// </para>
/// </remarks>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class TekkenStreamsDiscordForwarderService(
    ITwitchClient twitchClient,
    ITwitchAPI api,
    IMarsGrpcClient grpcClient,
    IConstantsProvider constantsProvider,
    IBusinessActivityLogger businessActivity,
    ILogger<TekkenStreamsDiscordForwarderService> logger
) : BackgroundService
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<
        string,
        byte
    > _tekkenChannels = new(StringComparer.OrdinalIgnoreCase);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        twitchClient.OnMessageReceived += OnMessageReceived;

        try
        {
            using var timer = new PeriodicTimer(TekkenStreamsSyncPolicyConstants.RefreshInterval);

            await SyncStreamsAsync(stoppingToken);

            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await SyncStreamsAsync(stoppingToken);
            }
        }
        finally
        {
            twitchClient.OnMessageReceived -= OnMessageReceived;
        }
    }

    /// <summary>
    /// Обновляет список каналов: выходит из завершившихся стримов и входит в
    /// новые.
    /// </summary>
    public async Task SyncStreamsAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (!twitchClient.IsConnected)
            {
                logger.LogDebug("Чат Twitch не подключён, синхронизация теккен-каналов отложена");
                return;
            }

            var streams = await GetRuTekkenStreamsAsync(cancellationToken);
            var streamLogins = streams
                .Select(stream => stream.UserLogin)
                .Where(login => !string.IsNullOrWhiteSpace(login))
                .ToArray();

            await LeaveStoppedStreamsAsync(streamLogins, cancellationToken);
            await JoinNewStreamsAsync(streamLogins, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("Синхронизация теккен-каналов прервана остановкой сервиса");
        }
        catch (ClientNotConnectedException ex)
        {
            logger.LogDebug(ex, "Чат Twitch отключился во время синхронизации теккен-каналов");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка синхронизации каналов теккен-стримов");
        }
    }

    /// <summary>
    /// Пересылает сообщение из чата теккен-стрима в Discord. Сообщения своего
    /// канала и чатов, куда пересылка не настроена, отбрасываются.
    /// </summary>
    public async Task OnMessageReceived(object? sender, OnMessageReceivedArgs args)
    {
        var channel = args.ChatMessage.Channel;
        var discordChannelId = ReadDiscordChannelId();

        if (
            channel.Equals(TwitchConstants.Channel, StringComparison.OrdinalIgnoreCase)
            || !TekkenStreamsSyncPolicy.ShouldForward(
                channel,
                _tekkenChannels.Keys,
                discordChannelId
            )
        )
        {
            return;
        }

        var message = TekkenStreamsSyncPolicy.FormatMessage(
            channel,
            args.ChatMessage.DisplayName,
            args.ChatMessage.Message
        );

        await grpcClient.Discord.SendMessageAsync(discordChannelId.ToString(), message);

        logger.LogDebug("Переслано сообщение из {Channel} в Discord", channel);
    }

    private async Task LeaveStoppedStreamsAsync(
        IReadOnlyCollection<string> streamLogins,
        CancellationToken cancellationToken
    )
    {
        var joined = twitchClient.JoinedChannels.Select(channel => channel.Channel).ToArray();
        var toLeave = TekkenStreamsSyncPolicy.BuildToLeave(
            joined,
            streamLogins,
            TwitchConstants.Channel
        );

        foreach (var channel in toLeave)
        {
            await twitchClient.LeaveChannelAsync(channel);
            _tekkenChannels.TryRemove(channel, out _);
            logger.LogInformation("Выход из чата канала {Channel}, стрим завершён", channel);
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "tekken-streams",
                    Action = "channel-left",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "system",
                    ActorDisplayName = "MARS.Twitch",
                    Platform = "Twitch",
                    SubjectType = "channel",
                    SubjectId = channel,
                    Summary = $"отписался от чата теккен-стрима {channel}",
                }
            );
        }

        await Task.CompletedTask;
    }

    private async Task JoinNewStreamsAsync(
        IReadOnlyCollection<string> streamLogins,
        CancellationToken cancellationToken
    )
    {
        var joined = twitchClient.JoinedChannels.Select(channel => channel.Channel).ToArray();
        var toJoin = TekkenStreamsSyncPolicy.BuildToJoin(
            streamLogins,
            joined,
            TwitchConstants.Channel
        );

        foreach (var login in toJoin)
        {
            await twitchClient.JoinChannelAsync(login);
            _tekkenChannels.TryAdd(login, 0);
            logger.LogInformation("Подключение к чату канала {Channel}", login);
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "tekken-streams",
                    Action = "channel-joined",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "system",
                    ActorDisplayName = "MARS.Twitch",
                    Platform = "Twitch",
                    SubjectType = "channel",
                    SubjectId = login,
                    Summary = $"подключился к чату теккен-стрима {login}",
                }
            );

            await Task.Delay(TekkenStreamsSyncPolicyConstants.JoinDelay, cancellationToken);
        }
    }

    private async Task<IReadOnlyList<TwitchStream>> GetRuTekkenStreamsAsync(
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<TwitchStream> result = [];

        try
        {
            var response = await api
                .Helix.Streams.GetStreamsAsync(
                    first: 100,
                    gameIds: [TekkenStreamsSyncPolicyConstants.TekkenGameId],
                    languages: [TekkenStreamsSyncPolicyConstants.StreamLanguage]
                )
                .WaitAsync(cancellationToken);

            result = response.Streams;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка получения списка теккен-стримов");
        }

        return result;
    }

    /// <summary>
    /// ID Discord-канала из общих констант. Читается при каждом использовании,
    /// поэтому изменённое переопределение подхватывается без перезапуска. Ноль
    /// означает «пересылка не настроена»: сообщения не отправляются, но сервис
    /// работает.
    /// </summary>
    private ulong ReadDiscordChannelId()
    {
        var value = constantsProvider.Get(TwitchSettingsKeys.TekkenStreamsDiscordChannelId);

        if (ulong.TryParse(value, out var channelId))
        {
            return channelId;
        }

        logger.LogDebug(
            "Константа '{Key}' не задана или имеет некорректное значение",
            TwitchSettingsKeys.TekkenStreamsDiscordChannelId
        );

        return 0;
    }
}
