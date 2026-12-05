using System.Reflection;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.TTS.Host;
using MARS.TTS.Infrastructure.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace MARS.TTS.Tests;

public class TtsListenerDiscoveryTests
{
    [Fact]
    public void TtsChatListenersAreDiscoveredByWolverine()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["RabbitMq:Host"] = "localhost";

        builder.AddMarsWolverine(
            "MARS.TTS",
            typeof(Program).Assembly,
            typeof(TtsChatMessageListener).Assembly
        );

        using var app = builder.Build();
        var options = app.Services.GetRequiredService<WolverineOptions>();

        Assert.DoesNotContain(
            "MISS -- Implements",
            options.DescribeHandlerMatch(typeof(TtsChatMessageListener))
        );
        Assert.Contains(
            "HIT -- Method name is 'Handle'",
            options.DescribeHandlerMatch(typeof(TtsChatMessageListener))
        );

        Assert.DoesNotContain(
            "MISS -- Implements",
            options.DescribeHandlerMatch(typeof(TtsRewardInputChatMessageListener))
        );
        Assert.Contains(
            "HIT -- Method name is 'Handle'",
            options.DescribeHandlerMatch(typeof(TtsRewardInputChatMessageListener))
        );
    }
}
