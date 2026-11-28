using System.Diagnostics.CodeAnalysis;

namespace MARS.Shared.Contracts.Alerts;

[ExcludeFromCodeCoverage]
public sealed record MikuMondayAlertCommandPayload(
    string TwitchId,
    string DisplayName,
    bool IsStreamer
) : AlertCommandPayload;
