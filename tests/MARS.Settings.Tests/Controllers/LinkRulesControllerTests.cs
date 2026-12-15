using MARS.Settings.Api.Controllers;
using MARS.Settings.Application;
using MARS.Settings.Infrastructure.Postgres.Repositories;
using MARS.Settings.Models;
using MARS.Settings.Tests;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Text;
using Microsoft.AspNetCore.Mvc;

namespace MARS.Settings.Tests.Controllers;

/// <summary>
/// REST-контракт панели: перечисления наружу строками, ошибки — в теле
/// OperationResult, а не HTTP-кодом.
/// </summary>
public sealed class LinkRulesControllerTests : IDisposable
{
    private readonly SettingsTestDbContextFactory _factory = new();
    private readonly LinkRulesController _controller;

    public LinkRulesControllerTests()
    {
        var service = new LinkRuleService(
            new LinkRuleRepository(_factory),
            new RecordingActivityLogger(),
            TimeProvider.System
        );
        _controller = new LinkRulesController(service);
    }

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task CreateReturnsNamedEnumsAndPlatformArray()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await _controller.Create(
            new LinkRuleSaveRequest(
                "Discord",
                2,
                true,
                "^https?://x\\.com/(\\w+)$",
                "https://y.com/$1",
                "DeleteElseReply",
                ["Discord", "Telegram"],
                "Whitelist",
                true,
                [new LinkRuleChatRefDto("Discord", "42", "Канал")]
            ),
            ct
        );

        var saved = Envelope(response);
        Assert.True(saved.Success);
        Assert.Equal("DeleteElseReply", saved.Result!.Action);
        Assert.Equal(["Telegram", "Discord"], saved.Result.Platforms);
        Assert.Equal("Whitelist", saved.Result.ChatScope);
        Assert.Equal("Discord", saved.Result.Chats.Single().Platform);
    }

    [Fact]
    public async Task UnknownEnumNameIsABusinessFailure()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await _controller.Create(
            new LinkRuleSaveRequest(
                "Правило",
                0,
                true,
                "x",
                "y",
                "Telegram",
                ["Telegram"],
                "All",
                false,
                []
            ),
            ct
        );

        var failed = Envelope(response);
        Assert.False(failed.Success);
        Assert.Contains("Неизвестное действие", failed.ErrorMessage!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetAndMasterSwitchWorkThroughController()
    {
        var ct = TestContext.Current.CancellationToken;

        await _controller.Create(
            new LinkRuleSaveRequest(
                "Правило",
                0,
                true,
                "x",
                "y",
                "Reply",
                ["Telegram"],
                "All",
                false,
                []
            ),
            ct
        );

        var switched = await _controller.SetMasterEnabled(new SetMasterEnabledRequest(false), ct);
        var snapshot = await _controller.Get(ct);

        Assert.True(
            Assert
                .IsType<OperationResult>(Assert.IsType<OkObjectResult>(switched.Result).Value)
                .Success
        );
        var result = Envelope(snapshot).Result!;
        Assert.False(result.MasterEnabled);
        Assert.Equal(
            LinkRuleAction.Reply.ToString(),
            result.Rules.Single(rule => rule.Name == "Правило").Action
        );
    }

    [Fact]
    public void ValidateReturnsErrorsInResultNotAsHttpStatus()
    {
        var response = _controller.Validate(new ValidateRuleRequest("(", "https://x.com/$1"));

        var result = Envelope(response);
        Assert.True(result.Success);
        Assert.False(result.Result!.IsValid);
        Assert.NotEmpty(result.Result.Errors);
    }

    /// <summary>
    /// Каталог переменных знает платформа, а не хранилище: правило с реальными
    /// именами Telegram должно и сохраняться, и проходить проверку.
    /// </summary>
    [Fact]
    public async Task PlatformVariablesInReplacementAreAccepted()
    {
        var ct = TestContext.Current.CancellationToken;
        const string replacement = "https://y.com/{chatId}/{messageLink}";

        var response = await _controller.Create(
            new LinkRuleSaveRequest(
                "Telegram",
                0,
                true,
                "^https?://x\\.com/\\w+$",
                replacement,
                "Reply",
                ["Telegram"],
                "All",
                false,
                []
            ),
            ct
        );
        var validation = _controller.Validate(new ValidateRuleRequest("x", replacement));

        var saved = Envelope(response);
        Assert.True(saved.Success);
        Assert.Equal(replacement, saved.Result!.Replacement);
        Assert.True(Envelope(validation).Result!.IsValid);
    }

    private static OperationResult<T> Envelope<T>(ActionResult<OperationResult<T>> response) =>
        Assert.IsType<OkObjectResult>(response.Result).Value is OperationResult<T> envelope
            ? envelope
            : throw new InvalidOperationException("контроллер вернул не OkObjectResult");
}
