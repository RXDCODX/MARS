using MARS.Discord.Application.Ports;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Contracts.TTS;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MARS.Discord.Infrastructure.Services.TtsVoiceRelay;

/// <summary>
/// Подключение Discord к хабу TTS по MessagePack.
/// </summary>
/// <remarks>
/// <para>
/// Discord — такой же слушатель, как браузерный плеер: пока соединение с хабом
/// открыто, <c>TtsHubPresence</c> видит клиента и очередь синтезирует речь.
/// Поэтому соединение поднимается только тогда, когда релей действительно
/// готов играть, и снимается вместе с маршрутизацией.
/// </para>
/// <para>
/// WAV из хаба приводится к формату VoiceNext здесь же: событие несёт аудио в
/// том виде, в котором его синтезировал TTS. Ошибка разбора не должна ронять
/// поток событий — фраза пропускается с предупреждением.
/// </para>
/// </remarks>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class SignalRTtsHubClient : ITtsHubClient, IAsyncDisposable
{
    /// <summary>
    /// Автопереподключение SignalR закрывает короткие обрывы. Если попытки
    /// исчерпаны, реконсиляция релея поднимет соединение заново.
    /// </summary>
    private static readonly TimeSpan[] ReconnectDelays =
    [
        TimeSpan.Zero,
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(5),
    ];

    private readonly string _hubUrl;
    private readonly IWavToPcmConverter _converter;
    private readonly ILogger<SignalRTtsHubClient> _logger;
    private readonly SemaphoreSlim _connectLock = new(1, 1);
    private HubConnection? _connection;

    public SignalRTtsHubClient(
        IOptions<ServiceEndpoints> endpoints,
        IWavToPcmConverter converter,
        ILogger<SignalRTtsHubClient> logger
    )
    {
        _hubUrl = $"{endpoints.Value.TTS.TrimEnd('/')}/hubs/tts";
        _converter = converter;
        _logger = logger;
    }

    public event Action<byte[], string>? AudioReceived;

    public event Action? Stopped;

    public event Action<bool>? StateChanged;

    public event Action? Reconnected;

    public bool IsConnected => _connection?.State == HubConnectionState.Connected;

    public async Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
    {
        await _connectLock.WaitAsync(cancellationToken);
        try
        {
            if (IsConnected)
            {
                return false;
            }

            var connection = _connection ??= BuildConnection();
            if (connection.State != HubConnectionState.Disconnected)
            {
                // Идёт автопереподключение: второй StartAsync на том же
                // соединении запрещён.
                return false;
            }

            await connection.StartAsync(cancellationToken);
            _logger.LogInformation("Discord подключился к хабу TTS {HubUrl}", _hubUrl);
            return true;
        }
        finally
        {
            _connectLock.Release();
        }
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        await _connectLock.WaitAsync(cancellationToken);
        try
        {
            var connection = _connection;
            if (connection is null || connection.State == HubConnectionState.Disconnected)
            {
                return;
            }

            await connection.StopAsync(cancellationToken);
            _logger.LogInformation("Discord отключился от хаба TTS {HubUrl}", _hubUrl);
        }
        finally
        {
            _connectLock.Release();
        }
    }

    public async Task<TtsPlaybackState?> GetStateAsync(
        CancellationToken cancellationToken = default
    )
    {
        var connection = _connection;
        if (connection is null || connection.State != HubConnectionState.Connected)
        {
            return null;
        }

        try
        {
            return await connection.InvokeAsync<TtsPlaybackState>(
                TtsHubEvents.GetState,
                cancellationToken
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Не удалось запросить состояние плеера TTS");
            return null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        var connection = _connection;
        _connection = null;
        if (connection is not null)
        {
            await connection.DisposeAsync();
        }

        _connectLock.Dispose();
    }

    private HubConnection BuildConnection()
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(_hubUrl)
            .AddMessagePackProtocol()
            .WithAutomaticReconnect(ReconnectDelays)
            .Build();

        // Аргументы события должны совпадать с вызовом TtsHubBroadcaster:
        // id, messageId, wav, sampleRate, durationMs, user, text. Неиспользуемые
        // параметры оставлены, чтобы число аргументов совпадало с отправленным.
        connection.On<string, string, byte[], int, int, object, string>(
            TtsHubEvents.AudioReady,
            (_, _, wav, _, _, _, text) => DispatchAudio(wav, text)
        );
        connection.On(
            TtsHubEvents.Stopped,
            () =>
            {
                InvokeSafely(Stopped);
                return Task.CompletedTask;
            }
        );
        connection.On<bool, double>(
            TtsHubEvents.StateChanged,
            (isStopped, _) =>
            {
                InvokeSafely(() => StateChanged?.Invoke(isStopped));
                return Task.CompletedTask;
            }
        );
        connection.Reconnected += _ =>
        {
            InvokeSafely(Reconnected);
            return Task.CompletedTask;
        };

        return connection;
    }

    private void DispatchAudio(byte[] wav, string text)
    {
        if (wav.Length == 0)
        {
            return;
        }

        try
        {
            var pcm = _converter.Convert(wav);
            InvokeSafely(() => AudioReceived?.Invoke(pcm, text ?? string.Empty));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось преобразовать WAV из хаба TTS");
        }
    }

    private void InvokeSafely(Action? handler)
    {
        if (handler is null)
        {
            return;
        }

        try
        {
            handler();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка обработчика события хаба TTS");
        }
    }
}
