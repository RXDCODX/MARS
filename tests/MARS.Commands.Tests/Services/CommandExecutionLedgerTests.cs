using System.Text.Json;
using MARS.Commands.Application.Services;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Domain.Entities;
using Moq;

namespace MARS.Commands.Tests.Services;

public sealed class CommandExecutionLedgerTests
{
    [Fact]
    public async Task AcceptPersistsInteractionCorrelationInExecutionAndOutbox()
    {
        CommandExecution? savedExecution = null;
        CommandOutboxMessage? savedOutbox = null;
        var repository = new Mock<ICommandExecutionRepository>();
        repository
            .Setup(repo =>
                repo.CreateWithOutboxAsync(
                    It.IsAny<CommandExecution>(),
                    It.IsAny<CommandOutboxMessage>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<CommandExecution, CommandOutboxMessage, CancellationToken>(
                (execution, outbox, _) =>
                {
                    savedExecution = execution;
                    savedOutbox = outbox;
                }
            )
            .ReturnsAsync(
                (CommandExecution execution, CommandOutboxMessage _, CancellationToken _) =>
                    execution
            );
        var ledger = new CommandExecutionLedger(repository.Object);
        var invocation = new CommandInvocation(
            "request-1",
            "Discord",
            "help",
            string.Empty,
            "42",
            "User",
            true,
            true,
            "42",
            string.Empty,
            string.Empty,
            "user",
            "corr-1"
        );

        await ledger.AcceptAsync(invocation, TestContext.Current.CancellationToken);

        Assert.NotNull(savedExecution);
        Assert.Equal("corr-1", savedExecution.InteractionCorrelationId);
        Assert.NotNull(savedOutbox);
        var restored = JsonSerializer.Deserialize<CommandInvocation>(savedOutbox.Payload);
        Assert.NotNull(restored);
        Assert.Equal("corr-1", restored.InteractionCorrelationId);
    }
}
