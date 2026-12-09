namespace MARS.Discord.Infrastructure.Services.Lavalink;

/// <summary>
/// Событие <c>TrackEndEvent</c> узла Lavalink v4: трек доиграл или был прерван.
/// </summary>
/// <remarks>
/// Релей ждёт это событие, чтобы следующая фраза начиналась после фактического
/// окончания предыдущей, а не по расчётной длительности TTS: иначе хвост
/// обрезался бы, а пауза между фразами накапливала бы дрейф.
/// </remarks>
/// <param name="GuildId">Гильдия, к плееру которой относится событие.</param>
/// <param name="Encoded">encoded-строка трека; <c>null</c>, если узел её не прислал.</param>
/// <param name="Reason">
/// Причина окончания: <c>FINISHED</c>, <c>STOPPED</c>, <c>REPLACED</c>,
/// <c>LOAD_FAILED</c> и т. п.
/// </param>
public sealed record LavalinkTrackEndEvent(ulong GuildId, string? Encoded, string? Reason);
