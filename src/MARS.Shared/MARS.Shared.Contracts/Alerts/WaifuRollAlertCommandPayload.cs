using System.Diagnostics.CodeAnalysis;

namespace MARS.Shared.Contracts.Alerts;

[ExcludeFromCodeCoverage]
public sealed record WaifuRollAlertCommandPayload(string TwitchId, string? HostName, string? Color)
    : AlertCommandPayload;
