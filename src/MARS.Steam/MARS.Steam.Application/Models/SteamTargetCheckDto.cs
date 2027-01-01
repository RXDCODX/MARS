namespace MARS.Steam.Application.Models;

/// <summary>Диагностика: что мешает получить лобби цели сейчас.</summary>
public sealed record SteamTargetCheckDto(bool IsOk, string Code, string Message);
