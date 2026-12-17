namespace MARS.Shared.Contracts.Alerts;

/// <summary>
/// Ручная активация VIP-алерта на оверлее для указанного зрителя.
/// </summary>
public sealed record VipAlertCommandPayload(string DisplayName) : AlertCommandPayload;
