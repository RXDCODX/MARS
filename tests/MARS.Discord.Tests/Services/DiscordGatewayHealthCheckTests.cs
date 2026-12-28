using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Discord.Infrastructure.Services.HealthCheck;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Moq;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Готовность Discord: Unhealthy ловит прод-инцидент с незапущенным gateway и
/// провалом пробы, Degraded оставляет HTTP 200 на время переподключения и
/// первого ожидания, Healthy — только при живом gateway и успешной пробе.
/// </summary>
public sealed class DiscordGatewayHealthCheckTests
{
    [Fact]
    public async Task HealthCheckUsesInjectedServices()
    {
        var gateway = new Mock<IDiscordGatewayStatus>();
        gateway
            .Setup(service => service.GetGatewayStatus())
            .Returns(Snapshot(DiscordGatewayConnectionState.Connected, true));
        var probe = new Mock<IDiscordHealthProbeService>();
        probe
            .Setup(service => service.GetStatus())
            .Returns(Probe(configured: true, DiscordHealthProbeState.Succeeded));
        var check = new DiscordGatewayHealthCheck(gateway.Object, probe.Object);

        var result = await check.CheckHealthAsync(
            new HealthCheckContext
            {
                Registration = new HealthCheckRegistration(
                    "discord-gateway",
                    _ => check,
                    null,
                    ["ready"]
                ),
            },
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    [Theory]
    [InlineData(DiscordGatewayConnectionState.Disconnected, false)]
    [InlineData(DiscordGatewayConnectionState.Faulted, false)]
    public void DisconnectedOrFaultedIsUnhealthy(
        DiscordGatewayConnectionState state,
        bool isConnected
    )
    {
        var result = DiscordGatewayHealthCheck.Evaluate(
            Snapshot(state, isConnected, reason: "token-missing"),
            Probe(configured: false, DiscordHealthProbeState.Disabled)
        );

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    [Fact]
    public void NullGatewaySnapshotIsUnhealthy()
    {
        var result = DiscordGatewayHealthCheck.Evaluate(
            null,
            Probe(configured: false, DiscordHealthProbeState.Disabled)
        );

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    [Theory]
    [InlineData(DiscordGatewayConnectionState.Connecting)]
    [InlineData(DiscordGatewayConnectionState.Reconnecting)]
    public void ConnectingOrReconnectingIsDegraded(DiscordGatewayConnectionState state)
    {
        var result = DiscordGatewayHealthCheck.Evaluate(
            Snapshot(state, false),
            Probe(configured: true, DiscordHealthProbeState.Succeeded)
        );

        Assert.Equal(HealthStatus.Degraded, result.Status);
    }

    [Fact]
    public void ConnectedButSessionInactiveIsUnhealthy()
    {
        var result = DiscordGatewayHealthCheck.Evaluate(
            Snapshot(DiscordGatewayConnectionState.Connected, false),
            Probe(configured: true, DiscordHealthProbeState.Succeeded)
        );

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    [Theory]
    [InlineData(false, DiscordHealthProbeState.Disabled)]
    [InlineData(false, DiscordHealthProbeState.Idle)]
    [InlineData(true, DiscordHealthProbeState.Idle)]
    [InlineData(true, DiscordHealthProbeState.Checking)]
    public void UnconfiguredOrFirstWaitingProbeIsDegraded(
        bool configured,
        DiscordHealthProbeState probeState
    )
    {
        var result = DiscordGatewayHealthCheck.Evaluate(
            Snapshot(DiscordGatewayConnectionState.Connected, true),
            Probe(configured, probeState)
        );

        Assert.Equal(HealthStatus.Degraded, result.Status);
    }

    [Theory]
    [InlineData(DiscordHealthProbeState.Failed)]
    [InlineData(DiscordHealthProbeState.ConfigError)]
    public void ConfiguredProbeFailureIsUnhealthy(DiscordHealthProbeState probeState)
    {
        var result = DiscordGatewayHealthCheck.Evaluate(
            Snapshot(DiscordGatewayConnectionState.Connected, true),
            Probe(configured: true, probeState, error: "провал")
        );

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.Contains("провал", result.Description!, StringComparison.Ordinal);
    }

    [Fact]
    public void ConnectedWithSucceededProbeIsHealthy()
    {
        var result = DiscordGatewayHealthCheck.Evaluate(
            Snapshot(DiscordGatewayConnectionState.Connected, true),
            Probe(configured: true, DiscordHealthProbeState.Succeeded)
        );

        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    [Fact]
    public void RegistrationAddsReadyHealthCheckAndResolvableProbe()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(Mock.Of<IDiscordGatewayService>());
        services.AddSingleton(Mock.Of<IDiscordGatewayStatus>());
        services.AddSingleton(Mock.Of<IMarsGrpcClient>());
        services.AddSingleton(Mock.Of<IBusinessActivityLogger>());
        services.AddDiscordHealthProbe();

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value;
        var registration = Assert.Single(options.Registrations);
        Assert.Equal("discord-gateway", registration.Name);
        Assert.Contains("ready", registration.Tags);
        Assert.NotNull(provider.GetRequiredService<IDiscordHealthProbeService>());
        Assert.IsAssignableFrom<IHealthCheck>(
            ActivatorUtilities.CreateInstance<DiscordGatewayHealthCheck>(provider)
        );
    }

    private static DiscordGatewayStatusSnapshot Snapshot(
        DiscordGatewayConnectionState state,
        bool isConnected,
        string? reason = null
    ) =>
        new(
            state,
            isConnected,
            null,
            null,
            reason,
            reason is null ? null : "ошибка",
            null,
            null,
            0,
            null
        );

    private static DiscordHealthProbeStatusSnapshot Probe(
        bool configured,
        DiscordHealthProbeState state,
        string? error = null
    ) => new(configured, configured ? 123UL : null, state, null, null, null, null, 0, error);
}
