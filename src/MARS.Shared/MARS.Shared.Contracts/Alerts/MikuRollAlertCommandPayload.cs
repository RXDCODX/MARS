using System.Diagnostics.CodeAnalysis;

namespace MARS.Shared.Contracts.Alerts;

[ExcludeFromCodeCoverage]
public sealed record MikuRollAlertCommandPayload(string TwitchId, string Login, string? Color)
    : AlertCommandPayload;
