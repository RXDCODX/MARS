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
/// Причина окончания: <c>finished</c>, <c>stopped</c>, <c>replaced</c>,
/// <c>loadFailed</c> и т. п. В Lavalink 4.2.2 значение приходит в нижнем
/// регистре.
/// </param>
/// <param name="Identifier">
/// Идентификатор трека из <c>track.info.identifier</c> (для HTTP-источника —
/// исходный URL). В отличие от <paramref name="Encoded"/>, совпадает с тем,
/// что вернул <c>loadtracks</c>: узел перекодирует трек для воспроизведения,
/// и encoded в событии отличается от выданного при загрузке.
/// </param>
public sealed record LavalinkTrackEndEvent(
    ulong GuildId,
    string? Encoded,
    string? Reason,
    string? Identifier = null
);
