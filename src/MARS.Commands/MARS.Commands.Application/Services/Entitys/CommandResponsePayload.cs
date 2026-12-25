using System;
using System.Diagnostics.CodeAnalysis;

namespace MARS.Commands.Application.Services.Entitys;

[ExcludeFromCodeCoverage]
public sealed record CommandResponsePayload(
    string Platform,
    string? ReplyTo,
    string? SourceMessageId,
    string Text,
    IReadOnlyList<MARS.Commands.Application.Services.Entitys.CommandAttachment>? Attachments = null
)
{
    public string? CallerId { get; init; }

    public string? CallerUserName { get; init; }

    public string? CallerDisplayName { get; init; }

    /// <summary>
    /// Корреляция slash-вызова Discord: по ней MARS.Discord доставляет ответ
    /// в исходный interaction, а при её отсутствии/истечении — в канал.
    /// </summary>
    public string? InteractionCorrelationId { get; init; }
}
