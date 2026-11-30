namespace MARS.Twitch.Models;

/// <summary>
/// Полный межсервисный DTO пользователя Twitch.
/// Содержит все data-поля доменной сущности, включая вычисляемые роли.
/// Даты остаются nullable на границе транспорта, чтобы отсутствие значения
/// в старом сообщении не маскировалось локальным DateTime.Now.
/// </summary>
public sealed record TwitchUserDto
{
    public required string TwitchId { get; init; }

    public required string UserLogin { get; init; }

    public required string DisplayName { get; init; }

    public string? ProfileImageUrl { get; init; }

    public string? ChatColor { get; init; }

    public bool IsModerator { get; init; }

    public bool IsVip { get; init; }

    public bool IsBroadcaster { get; init; }

    public bool IsSimpleUser { get; init; }

    public string? AliasNickname { get; init; }

    public bool IsInBlockList { get; init; }

    public DateTime? FollowedAt { get; init; }

    public DateTime? LastUpdated { get; init; }

    public DateTime? CreatedAt { get; init; }
}
