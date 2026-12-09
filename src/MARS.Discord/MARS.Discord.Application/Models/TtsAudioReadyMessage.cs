namespace MARS.Discord.Application.Models;

/// <summary>
/// Готовая фраза TTS из хаба, которую нужно отдать узлу Lavalink.
/// </summary>
/// <remarks>
/// Соответствует широковещательному событию <c>TtsAudioReady</c>:
/// id, messageId, WAV, частота, длительность, автор, текст. Автор и messageId
/// не используются релеем, но остаются в контракте, чтобы подписка SignalR
/// совпадала с отправкой из TTS. WAV кладётся в <c>ITtsAudioBuffer</c>, а узлу
/// передаётся ссылка на эндпоинт <c>/tts/audio/{id}</c>.
/// </remarks>
public sealed record TtsAudioReadyMessage(
    string Id,
    string MessageId,
    byte[] Wav,
    int SampleRate,
    int DurationMs,
    object? User,
    string Text
);
