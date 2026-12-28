using System.Diagnostics;
using System.Reflection;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Http;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Services;
using MARS.Twitch.Infrastructure.Services.Connection;
using MARS.Twitch.Infrastructure.Services.EventSub;
using MARS.Twitch.Infrastructure.Services.PuntoSwitcher;
using MARS.Twitch.Infrastructure.Services.WeddingAnniversary;

namespace MARS.Twitch.Infrastructure.Services.ServerStats;

/// <summary>
/// Собирает статистику процесса Twitch и состояния подключений.
/// </summary>
/// <remarks>
/// Расчёт выполняется фоновым прогревом и по требованию. Ошибки внешних
/// сервисов (AudioController, TTS, Discord) не роняют снимок: панель должна
/// показать «выключено», а не 500. Исключения ядра (годовщина из БД) остаются
/// ошибкой запроса.
/// </remarks>
public sealed class ServerStatsSnapshotService(
    EventSubService eventSubService,
    ITwitchConnectionState twitchConnectionManager,
    WeddingAnniversaryService weddingAnniversaryService,
    IPuntoSwitcherService puntoSwitcherService,
    IAudioControllerClient audioControllerClient,
    IMarsGrpcClient grpcClient,
    IDiscordStatusClient discordStatusClient,
    TokenService tokenService,
    ILogger<ServerStatsSnapshotService> logger,
    ITwitchChatLivenessState? chatLivenessState = null
) : IServerStatsSnapshotService
{
    private static readonly Stopwatch UptimeStopwatch = Stopwatch.StartNew();

    private static readonly string AssemblyVersion = NormalizeVersion(
        typeof(ServerStatsSnapshotService)
            .Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion
    );

    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile ServerStatsResponse? _snapshot;

    public ServerStatsResponse? Current => _snapshot;

    public async Task<ServerStatsResponse> GetSnapshotAsync(
        CancellationToken cancellationToken = default
    )
    {
        var snapshot = _snapshot;
        return snapshot ?? await RefreshAsync(cancellationToken);
    }

    public async Task<ServerStatsResponse> RefreshAsync(
        CancellationToken cancellationToken = default
    )
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var snapshot = await BuildAsync(cancellationToken);
            _snapshot = snapshot;
            return snapshot;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<ServerStatsResponse> BuildAsync(CancellationToken cancellationToken)
    {
        using var process = Process.GetCurrentProcess();
        var totalMemory = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        var workingSet = process.WorkingSet64;
        var privateMemory = process.PrivateMemorySize64;
        var gcHeap = GC.GetTotalMemory(forceFullCollection: false);
        var cpuUsage = GetCpuUsage(process);

        var audioControllerConnected = await audioControllerClient.CheckHealthAsync(
            cancellationToken
        );
        var ttsStatus = await TryGetTtsStatusAsync(cancellationToken);
        var discordStatus = await discordStatusClient.GetStatusAsync(cancellationToken);
        var relay = discordStatus?.TtsRelay;

        var nearestAnniversary = await weddingAnniversaryService.GetNearestAnniversaryAsync(
            cancellationToken
        );

        var ownerToken = await tokenService.GetTokenAsync(
            TwitchAccountKind.Owner,
            cancellationToken
        );
        var botToken = await tokenService.GetTokenAsync(TwitchAccountKind.Bot, cancellationToken);
        var chatLiveness = chatLivenessState?.Snapshot;

        return new ServerStatsResponse
        {
            CpuUsagePercent = cpuUsage,
            MemoryWorkingSetBytes = workingSet,
            MemoryPrivateBytes = privateMemory,
            MemoryGcHeapBytes = gcHeap,
            MemoryTotalBytes = totalMemory,
            UptimeSeconds = UptimeStopwatch.Elapsed.TotalSeconds,
            ThreadCount = process.Threads.Count,
            OsVersion = Environment.OSVersion.ToString(),
            RuntimeVersion = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
            Version = AssemblyVersion,
            MachineName = Environment.MachineName,
            ProcessorCount = Environment.ProcessorCount,
            IsEventSubConnected = eventSubService.IsWebSocketConnected,
            IsTwitchChatConnected = twitchConnectionManager.IsConnected,
            IsOwnerTokenValid =
                ownerToken is not null
                && ownerToken.NeedsReauthAt is null
                && TokenService.IsTokenFresh(ownerToken),
            IsBotTokenValid =
                botToken is not null
                && botToken.NeedsReauthAt is null
                && TokenService.IsTokenFresh(botToken),
            ActiveChatAccount = twitchConnectionManager.ActiveChatAccount,
            IsChatFallback = twitchConnectionManager.IsChatFallback,
            TwitchChatLastProbeAtUtc = chatLiveness?.LastProbeAtUtc,
            TwitchChatLastProbeSucceeded = chatLiveness?.LastProbeSucceeded,
            TwitchChatLastProbeError = chatLiveness?.LastProbeError,
            TwitchChatLastProbeLatencyMs = chatLiveness?.LastProbeLatencyMs,
            TwitchChatLastPingAtUtc = chatLiveness?.LastPingAtUtc,
            IsPuntoSwitcherEnabled = puntoSwitcherService.IsFilterEnabled,
            IsAudioControllerConnected = audioControllerConnected,
            IsTtsServiceAvailable = ttsStatus is not null,
            IsTtsConnected = ttsStatus is { ConnectedClients: > 0 },
            IsTtsFilterEnabled = ttsStatus?.FilterEnabled ?? false,
            IsDiscordTtsRelayEnabled = relay?.IsVoiceRoutingEnabled ?? false,
            DiscordGatewayConnected =
                discordStatus?.IsConnected ?? relay?.GatewayConnected ?? false,
            DiscordGatewayState = discordStatus?.State,
            DiscordGatewayLastConnectedAtUtc = discordStatus?.LastConnectedAtUtc,
            DiscordGatewayLastDisconnectedAtUtc = discordStatus?.LastDisconnectedAtUtc,
            DiscordGatewayDisconnectReason = discordStatus?.DisconnectReason,
            DiscordGatewayLastError = discordStatus?.LastError,
            DiscordGatewayLastHeartbeatAtUtc = discordStatus?.LastHeartbeatAtUtc,
            DiscordGatewayLastHeartbeatLatencyMs = discordStatus?.LastHeartbeatLatencyMs,
            DiscordGatewayReconnectAttempts = discordStatus?.ReconnectAttempts ?? 0,
            DiscordGatewayNextReconnectAtUtc = discordStatus?.NextReconnectAtUtc,
            DiscordHealthCheckConfigured = discordStatus?.HealthCheckConfigured ?? false,
            DiscordHealthCheckState = discordStatus?.HealthCheckState,
            DiscordHealthCheckLastError = discordStatus?.HealthCheckLastError,
            DiscordHealthCheckLastLatencyMs = discordStatus?.HealthCheckLastLatencyMs,
            LavalinkConnected = relay?.LavalinkConnected ?? false,
            TtsHubConnected = relay?.TtsHubConnected ?? false,
            DiscordRelayState = DescribeRelayState(relay),
            GeneratedAtUtc = DateTimeOffset.UtcNow,
            NearestWeddingAnniversaryName = nearestAnniversary?.AnniversaryName,
            NearestWeddingAnniversaryDate = nearestAnniversary?.AnniversaryDate,
            NearestWeddingAnniversaryUser = nearestAnniversary?.DisplayName,
        };
    }

    /// <summary>
    /// Версия сборки без суффикса метаданных (<c>1.0.0+sha</c> → <c>1.0.0</c>).
    /// </summary>
    internal static string NormalizeVersion(string? informationalVersion)
    {
        if (string.IsNullOrWhiteSpace(informationalVersion))
        {
            return string.Empty;
        }

        var metadataIndex = informationalVersion.IndexOf('+');
        return metadataIndex >= 0 ? informationalVersion[..metadataIndex] : informationalVersion;
    }

    private async Task<TtsStatusResult?> TryGetTtsStatusAsync(CancellationToken cancellationToken)
    {
        try
        {
            var status = await grpcClient.Tts.GetStatusAsync(cancellationToken);
            return new TtsStatusResult(status.FilterEnabled, status.ConnectedClients);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogDebug(exception, "TTS status request failed");
            return null;
        }
    }

    /// <summary>
    /// Текстовая причина состояния релея. Первые три условия — нештатные
    /// (инфраструктура), остальные — штатная бизнес-логика: цель или бот не в
    /// канале.
    /// </summary>
    private static string DescribeRelayState(DiscordRelayStatus? relay)
    {
        if (relay is null)
        {
            return "unknown";
        }

        if (!relay.GatewayConnected)
        {
            return "discord-gateway-down";
        }

        if (!relay.LavalinkConnected)
        {
            return "lavalink-down";
        }

        if (!relay.TtsHubConnected)
        {
            return "tts-hub-down";
        }

        if (relay.IsVoiceRoutingEnabled)
        {
            return "routing-active";
        }

        if (!relay.TargetUserInChannel)
        {
            return "target-not-in-channel";
        }

        return relay.BotInChannel ? "idle" : "bot-not-in-channel";
    }

    private static double GetCpuUsage(Process process)
    {
        try
        {
            var cpuTime = process.TotalProcessorTime;
            var uptime =
                process.ExitTime == DateTime.MaxValue
                    ? DateTime.Now - process.StartTime.ToUniversalTime()
                    : process.ExitTime - process.StartTime;

            if (uptime.TotalMilliseconds <= 0)
            {
                return 0;
            }

            return Math.Round(
                (
                    cpuTime.TotalMilliseconds
                    / (uptime.TotalMilliseconds * Environment.ProcessorCount)
                ) * 100,
                2
            );
        }
        catch (Exception)
        {
            // Process may have exited or CPU stats unavailable; treat as zero.
            return 0;
        }
    }

    private sealed record TtsStatusResult(bool FilterEnabled, int ConnectedClients);
}
