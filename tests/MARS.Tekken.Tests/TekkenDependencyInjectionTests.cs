using MARS.Tekken.Application.Ports;
using MARS.Tekken.Infrastructure.DependencyInjection;
using MARS.Tekken.Infrastructure.Postgres.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.Tekken.Tests;

public sealed class TekkenDependencyInjectionTests
{
    [Fact]
    public void AddTekkenIntegration_RegistersPortsAndWorker()
    {
        var services = new ServiceCollection();

        services.AddTekkenIntegration();

        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(ITekkenApiClient));
        Assert.Contains(
            services,
            descriptor => descriptor.ServiceType == typeof(ISteamAuthTicketProvider)
        );
        Assert.Contains(
            services,
            descriptor =>
                descriptor.ServiceType == typeof(Microsoft.Extensions.Hosting.IHostedService)
        );
    }

    [Fact]
    public void AddTekkenPersistence_RegistersRepository()
    {
        var services = new ServiceCollection();

        services.AddTekkenPersistence();

        Assert.Contains(
            services,
            descriptor => descriptor.ServiceType == typeof(ITekkenRepository)
        );
    }
}
