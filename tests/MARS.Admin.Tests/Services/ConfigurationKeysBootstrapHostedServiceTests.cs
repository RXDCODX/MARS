using MARS.Admin.Infrastructure.Postgres.Configuration;
using MARS.Admin.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Admin.Tests.Services;

/// <summary>
/// Автозаполнение ключей конфигурации при старте админки: переменные окружения
/// попадают в БД без секретов — таблица читается неаутентифицированным GET.
/// </summary>
public class ConfigurationKeysBootstrapHostedServiceTests
{
    [Fact]
    public async Task EnvironmentVariablesAreCopiedWithoutSecrets()
    {
        Environment.SetEnvironmentVariable("MARS_ADMIN_BOOTSTRAP_TEST_VALUE", "открытое значение");
        Environment.SetEnvironmentVariable(
            "MARS_ADMIN_BOOTSTRAP_TEST_SECRET",
            "секретное значение"
        );

        try
        {
            var factory = new AdminDbContextFactory();
            var service = new ConfigurationKeysBootstrapHostedService(
                factory,
                NullLogger<ConfigurationKeysBootstrapHostedService>.Instance
            );

            await service.StartAsync(TestContext.Current.CancellationToken);

            await using var dbContext = await factory.CreateDbContextAsync(
                TestContext.Current.CancellationToken
            );
            var variables = await dbContext.EnvironmentVariables.ToListAsync(
                TestContext.Current.CancellationToken
            );
            var plain = variables.Single(variable =>
                variable.Key == "MARS_ADMIN_BOOTSTRAP_TEST_VALUE"
            );

            Assert.Equal("открытое значение", plain.Value);
            Assert.DoesNotContain(
                variables,
                variable => variable.Key == "MARS_ADMIN_BOOTSTRAP_TEST_SECRET"
            );
        }
        finally
        {
            Environment.SetEnvironmentVariable("MARS_ADMIN_BOOTSTRAP_TEST_VALUE", null);
            Environment.SetEnvironmentVariable("MARS_ADMIN_BOOTSTRAP_TEST_SECRET", null);
        }
    }

    [Fact]
    public async Task StopIsNoOp()
    {
        var service = new ConfigurationKeysBootstrapHostedService(
            new AdminDbContextFactory(),
            NullLogger<ConfigurationKeysBootstrapHostedService>.Instance
        );

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Упавшая база не должна ронять старт сервиса: иначе админка не поднялась
    /// бы из-за необязательного автозаполнения ключей.
    /// </summary>
    [Fact]
    public async Task DatabaseFailureIsSwallowed()
    {
        var factory = new Mock<IDbContextFactory<AdminDbContext>>();
        factory
            .Setup(instance => instance.CreateDbContextAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("db down"));
        var logger =
            new Mock<Microsoft.Extensions.Logging.ILogger<ConfigurationKeysBootstrapHostedService>>();
        var service = new ConfigurationKeysBootstrapHostedService(factory.Object, logger.Object);

        await service.StartAsync(TestContext.Current.CancellationToken);

        logger.Verify(
            instance =>
                instance.Log(
                    Microsoft.Extensions.Logging.LogLevel.Error,
                    It.IsAny<Microsoft.Extensions.Logging.EventId>(),
                    It.IsAny<It.IsAnyType>(),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()
                ),
            Times.Once
        );
    }
}
