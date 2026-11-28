using System.Diagnostics.CodeAnalysis;

namespace MARS.Shared.Contracts.Alerts;

[ExcludeFromCodeCoverage]
public sealed record FrogRollAlertCommandPayload(string TwitchId, string Login, string? Color)
    : AlertCommandPayload;
