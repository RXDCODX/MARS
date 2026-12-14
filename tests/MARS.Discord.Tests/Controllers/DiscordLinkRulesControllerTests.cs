using MARS.Discord.Api.Controllers;
using MARS.Discord.Api.Models;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Discord.Tests.Controllers;

/// <summary>
/// Данные панели правил Discord: каталог переменных, каналы гильдий и
/// предпросмотр шаблона, включая русскую ошибку невалидного regex.
/// </summary>
public class DiscordLinkRulesControllerTests
{
    [Fact]
    public void VariablesContainCatalogWithoutBraces()
    {
        var controller = Create(new Mock<IDiscordGatewayStatus>().Object);

        var payload = Payload(controller.GetVariables());

        Assert.True(payload.Success);
        Assert.Contains(payload.Data, variable => variable.Name == "chatId");
        Assert.Contains(payload.Data, variable => variable.Name == "messageLink");
        Assert.All(payload.Data, variable => Assert.DoesNotContain("{", variable.Name));
    }

    [Fact]
    public async Task ChannelsAreReturnedFromGateway()
    {
        var gateway = new Mock<IDiscordGatewayStatus>();
        gateway
            .Setup(service => service.ListGuildTextChannelsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new DiscordChannelOption("10", "Гильдия / #general")]);
        var controller = Create(gateway.Object);

        var result = await controller.GetChannels(TestContext.Current.CancellationToken);

        var payload = Payload(result);
        Assert.True(payload.Success);
        var option = Assert.Single(payload.Data);
        Assert.Equal("10", option.Id);
        Assert.Equal("Гильдия / #general", option.Title);
    }

    [Fact]
    public async Task ChannelFailureIsReturnedAsBadResult()
    {
        var gateway = new Mock<IDiscordGatewayStatus>();
        gateway
            .Setup(service => service.ListGuildTextChannelsAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Discord недоступен"));
        var controller = Create(gateway.Object);

        var result = await controller.GetChannels(TestContext.Current.CancellationToken);

        Assert.False(Payload(result).Success);
    }

    [Fact]
    public void PreviewReturnsReplacedLinks()
    {
        var controller = Create(new Mock<IDiscordGatewayStatus>().Object);

        var result = controller.Preview(
            new DiscordLinkRulePreviewRequest(
                @"https?://twitter\.com/(\S+)",
                "https://fixupx.com/$1",
                "смотри https://twitter.com/x/status/1"
            )
        );

        var payload = Payload(result);
        Assert.True(payload.Success);
        Assert.True(payload.Data.Changed);
        Assert.Equal("https://fixupx.com/x/status/1", Assert.Single(payload.Data.Links));
    }

    [Fact]
    public void PreviewWithoutMatchIsNotChanged()
    {
        var controller = Create(new Mock<IDiscordGatewayStatus>().Object);

        var result = controller.Preview(
            new DiscordLinkRulePreviewRequest(
                @"https?://twitter\.com/(\S+)",
                "https://fixupx.com/$1",
                "текст без ссылки"
            )
        );

        var payload = Payload(result);
        Assert.True(payload.Success);
        Assert.False(payload.Data.Changed);
        Assert.Empty(payload.Data.Links);
    }

    [Fact]
    public void InvalidRegexIsReportedInRussian()
    {
        var controller = Create(new Mock<IDiscordGatewayStatus>().Object);

        var result = controller.Preview(
            new DiscordLinkRulePreviewRequest("(", "https://fixupx.com/$1", "текст")
        );

        var payload = Payload(result);
        Assert.False(payload.Success);
        Assert.NotNull(payload.Message);
        Assert.Contains("регулярное выражение", payload.Message);
    }

    private static T Payload<T>(ActionResult<T> result)
    {
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        return Assert.IsType<T>(ok.Value);
    }

    private static DiscordLinkRulesController Create(IDiscordGatewayStatus gateway) =>
        new(gateway, NullLogger<DiscordLinkRulesController>.Instance);
}
