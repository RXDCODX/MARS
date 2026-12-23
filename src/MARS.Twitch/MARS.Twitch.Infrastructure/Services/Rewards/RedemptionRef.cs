namespace MARS.Twitch.Infrastructure.Services.Rewards;

/// <summary>Ожидающее погашение: кто, сколько баллов и какой идентификатор.</summary>
public sealed record RedemptionRef(string Id, string UserId, long Cost);
