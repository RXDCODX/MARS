namespace MARS.Platform.Infrastructure.Grpc.Tts;

/// <summary>
/// Текущее состояние TTS: включён ли фильтр дубликатов и сколько плееров
/// подключено к хабу.
/// </summary>
public sealed record TtsStatus(bool FilterEnabled, int ConnectedClients);
