using System.Diagnostics.CodeAnalysis;

namespace MARS.Shared.Contracts.Alerts;

[ExcludeFromCodeCoverage]
public sealed record FumoRollAlertCommandPayload(string TwitchId, string Login, string? Color)
    : AlertCommandPayload;
