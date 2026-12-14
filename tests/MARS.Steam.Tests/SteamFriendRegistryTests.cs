using MARS.Steam.Infrastructure.Steam;

namespace MARS.Steam.Tests;

/// <summary>Список друзей бот-аккаунта: по нему определяется статус «не в друзьях».</summary>
public sealed class SteamFriendRegistryTests
{
    [Fact]
    public void ReplaceDefinesCurrentFriendship()
    {
        var registry = new SteamFriendRegistry();

        registry.Replace([76561197960287930UL]);

        Assert.True(registry.IsFriend(76561197960287930));
        Assert.False(registry.IsFriend(76561197960287931));
    }

    [Fact]
    public void ReplaceDropsRemovedFriends()
    {
        var registry = new SteamFriendRegistry();
        registry.Replace([76561197960287930UL, 76561197960287931UL]);

        registry.Replace([76561197960287931UL]);

        Assert.False(registry.IsFriend(76561197960287930));
        Assert.True(registry.IsFriend(76561197960287931));
    }

    [Fact]
    public void ClearForgetsEveryone()
    {
        var registry = new SteamFriendRegistry();
        registry.Replace([76561197960287930UL]);

        registry.Clear();

        Assert.False(registry.IsFriend(76561197960287930));
    }
}
