namespace MARS.Gateway.Tests;

public class RedisStackTests
{
    [Fact]
    public void RedisServicePresent()
    {
        var block = ComposeFile.Block("redis");
        Assert.Contains("redis:7-alpine", block);
        Assert.Contains("redis-cli ping", block);
    }

    [Fact]
    public void WaifuGachaUsesRedisConnectionString()
    {
        var block = ComposeFile.Block("waifu-gacha");
        Assert.Contains("Redis__ConnectionString", block);
    }
}
