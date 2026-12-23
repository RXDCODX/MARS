namespace MARS.Twitch.Infrastructure.Services.Rewards;

/// <summary>Страница ожидающих погашений и курсор следующей страницы.</summary>
public sealed record RedemptionPage(IReadOnlyList<RedemptionRef> Items, string? Cursor);
