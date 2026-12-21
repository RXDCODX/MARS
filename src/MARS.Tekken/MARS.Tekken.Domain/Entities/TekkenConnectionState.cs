namespace MARS.Tekken.Domain.Entities;

/// <summary>Rolling-сессия Cosmos API для аккаунта-коллектора.</summary>
public sealed class TekkenConnectionState
{
    private const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;

    public string? BackendUserId { get; set; }

    /// <summary>Зашифрованная rolling-сессия; открытый токен в базу не пишется.</summary>
    public string? ProtectedSession { get; set; }

    public DateTimeOffset? LastAuthorizedAtUtc { get; set; }
}
