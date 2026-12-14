namespace MARS.Steam.Application.Services;

/// <summary>Разобранная ссылка на профиль.</summary>
public sealed record SteamProfileReference(SteamProfileReferenceKind Kind, string Value);
