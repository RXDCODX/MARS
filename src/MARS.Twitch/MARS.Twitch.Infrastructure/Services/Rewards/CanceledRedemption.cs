namespace MARS.Twitch.Infrastructure.Services.Rewards;

/// <summary>Отменённое погашение: идентификатор и возвращённые баллы.</summary>
public sealed record CanceledRedemption(string Id, long Cost);
