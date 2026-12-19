namespace MARS.Shared.Contracts.Messaging;

/// <summary>
/// Изменение публичного ключа RootState (тема пульта или оверлея SoundRequest).
/// Значение не сериализуется для секретных ключей: их владелец не публикует.
/// </summary>
public sealed class RootStateChangedEvent : IMarsEventMessage
{
    public string Name { get; set; } = string.Empty;

    public string Value { get; set; } = string.Empty;

    /// <summary><c>created</c>, <c>updated</c> или <c>deleted</c>.</summary>
    public string ChangeKind { get; set; } = string.Empty;
}
