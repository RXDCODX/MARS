namespace MARS.Telegram.Application.Services;

/// <summary>
/// Запись списка доступа к PyroAlerts и источник этого доступа.
/// </summary>
/// <param name="Name">Отображаемое имя пользователя или его Telegram id.</param>
/// <param name="Source">
/// <c>manual</c> — выдан вручную, <c>chat</c> — текущее членство в донатном чате,
/// <c>manual+chat</c> — оба источника одновременно.
/// </param>
public sealed record PyroAlertsWhitelistEntry(string Name, string Source);
