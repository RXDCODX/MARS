using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.Shared.Tests.Configuration.Constants;

/// <summary>
/// Приоритет значений и живое обновление конфигурации: переопределение из Admin
/// главнее окружения, окружение главнее файла .constants, а IOptionsMonitor
/// видит изменения без пересоздания хоста.
/// </summary>
public class ConstantsProviderTests : IDisposable
{
    private const string ConstantsFileName = ".constants-test";
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("mars-constants-");

    public void Dispose()
    {
        _root.Delete(recursive: true);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task OverrideBeatsEnvironmentAndEnvironmentBeatsFile()
    {
        WriteConstants("MEDIA_GIT_ENABLED=false");
        var (configuration, configurationProvider) = CreateConfiguration(
            new Dictionary<string, string?> { ["MediaGit:Enabled"] = "true" }
        );
        using var provider = CreateProvider(
            configuration,
            configurationProvider,
            new NullConstantsOverrideSource()
        );

        await provider.StartAsync(TestContext.Current.CancellationToken);

        try
        {
            Assert.Equal("true", configuration["MediaGit:Enabled"]);

            provider.Apply("MEDIA_GIT_ENABLED", "from-override", "updated");
            Assert.Equal("from-override", configuration["MediaGit:Enabled"]);

            provider.Apply("MEDIA_GIT_ENABLED", string.Empty, "deleted");
            Assert.Equal("true", configuration["MediaGit:Enabled"]);
        }
        finally
        {
            await provider.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task FileValueIsUsedWithoutEnvironmentOrOverride()
    {
        WriteConstants("MEDIA_GIT_ENABLED=false");
        var (configuration, configurationProvider) = CreateConfiguration();
        using var provider = CreateProvider(
            configuration,
            configurationProvider,
            new NullConstantsOverrideSource()
        );

        await provider.StartAsync(TestContext.Current.CancellationToken);

        try
        {
            Assert.Equal("false", configuration["MediaGit:Enabled"]);
        }
        finally
        {
            await provider.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task ApplyUpdatesOptionsMonitorWithoutRecreatingHost()
    {
        WriteConstants("MEDIA_GIT_ENABLED=false");
        var (configuration, configurationProvider) = CreateConfiguration();
        var services = new ServiceCollection();
        services.AddOptions<MediaGitOptions>().Bind(configuration.GetSection("MediaGit"));

        using var serviceProvider = services.BuildServiceProvider();
        var monitor = serviceProvider.GetRequiredService<IOptionsMonitor<MediaGitOptions>>();
        using var provider = CreateProvider(
            configuration,
            configurationProvider,
            new NullConstantsOverrideSource()
        );

        await provider.StartAsync(TestContext.Current.CancellationToken);

        try
        {
            Assert.False(monitor.CurrentValue.Enabled);

            provider.Apply("MEDIA_GIT_ENABLED", "true", "updated");

            Assert.True(monitor.CurrentValue.Enabled);

            provider.Apply("MEDIA_GIT_ENABLED", string.Empty, "deleted");

            Assert.False(monitor.CurrentValue.Enabled);
        }
        finally
        {
            await provider.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task FailingSourceKeepsLastKnownValues()
    {
        WriteConstants("MEDIA_GIT_ENABLED=false");
        var (configuration, configurationProvider) = CreateConfiguration();
        var source = new FakeOverrideSource
        {
            Values = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["MEDIA_GIT_ENABLED"] = "true",
            },
        };
        using var provider = CreateProvider(configuration, configurationProvider, source);

        await provider.StartAsync(TestContext.Current.CancellationToken);

        try
        {
            Assert.Equal("true", configuration["MediaGit:Enabled"]);

            source.Failure = new InvalidOperationException("boom");
            await provider.RefreshAsync(TestContext.Current.CancellationToken);

            Assert.Equal("true", configuration["MediaGit:Enabled"]);
        }
        finally
        {
            await provider.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task EmptySourceOnRefreshKeepsAppliedOverride()
    {
        WriteConstants("MEDIA_GIT_ENABLED=false");
        var (configuration, configurationProvider) = CreateConfiguration();
        var source = new FakeOverrideSource();
        using var provider = CreateProvider(configuration, configurationProvider, source);

        await provider.StartAsync(TestContext.Current.CancellationToken);

        try
        {
            provider.Apply("MEDIA_GIT_ENABLED", "true", "updated");
            Assert.Equal("true", configuration["MediaGit:Enabled"]);

            await provider.RefreshAsync(TestContext.Current.CancellationToken);

            Assert.Equal("true", configuration["MediaGit:Enabled"]);
        }
        finally
        {
            await provider.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task EmptySourceAtStartupKeepsFileDefault()
    {
        WriteConstants("MEDIA_GIT_ENABLED=false");
        var (configuration, configurationProvider) = CreateConfiguration();
        var source = new FakeOverrideSource();
        using var provider = CreateProvider(configuration, configurationProvider, source);

        await provider.StartAsync(TestContext.Current.CancellationToken);

        try
        {
            Assert.Equal("false", configuration["MediaGit:Enabled"]);
        }
        finally
        {
            await provider.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task FailingSourceAtStartupKeepsFileDefaults()
    {
        WriteConstants("MEDIA_GIT_ENABLED=false");
        var (configuration, configurationProvider) = CreateConfiguration();
        var source = new FakeOverrideSource { Failure = new InvalidOperationException("boom") };
        using var provider = CreateProvider(configuration, configurationProvider, source);

        await provider.StartAsync(TestContext.Current.CancellationToken);

        try
        {
            Assert.Equal("false", configuration["MediaGit:Enabled"]);
        }
        finally
        {
            await provider.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task MissingFileOnRefreshKeepsLastKnownValues()
    {
        var path = WriteConstants("MEDIA_GIT_ENABLED=false");
        var (configuration, configurationProvider) = CreateConfiguration();
        using var provider = CreateProvider(
            configuration,
            configurationProvider,
            new NullConstantsOverrideSource()
        );

        await provider.StartAsync(TestContext.Current.CancellationToken);

        try
        {
            Assert.Equal("false", configuration["MediaGit:Enabled"]);

            File.Delete(path);
            await provider.RefreshAsync(TestContext.Current.CancellationToken);

            Assert.Equal("false", configuration["MediaGit:Enabled"]);
        }
        finally
        {
            await provider.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// ConfigurationManager хоста уже прочитан другими сервисами к моменту
    /// AddMarsConstants; источник обязан попасть в цепочку и перекрывать
    /// значения, лежавшие в конфигурации до него.
    /// </summary>
    [Fact]
    public async Task AddMarsConstants_AddsWinningProviderToConfigurationManager()
    {
        WriteConstants("MEDIA_GIT_ENABLED=false");
        var manager = new ConfigurationManager();
        manager.AddInMemoryCollection(
            new Dictionary<string, string?> { ["MediaGit:Enabled"] = "true" }
        );
        Assert.Equal("true", manager["MediaGit:Enabled"]);

        var hostEnvironment = new TestHostEnvironment(_root.FullName);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(manager);
        services.AddSingleton<IHostEnvironment>(hostEnvironment);
        services.AddMarsConstants(manager, hostEnvironment);
        using var serviceProvider = services.BuildServiceProvider();
        var provider = serviceProvider.GetRequiredService<ConstantsProvider>();

        await provider.StartAsync(TestContext.Current.CancellationToken);

        try
        {
            Assert.Equal("true", manager["MediaGit:Enabled"]);

            provider.Apply("MEDIA_GIT_ENABLED", "from-override", "updated");

            Assert.Equal("from-override", manager["MediaGit:Enabled"]);
        }
        finally
        {
            await provider.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task ValuesNeverReachTheLog()
    {
        const string Value = "TOP_SECRET_CONSTANT_VALUE";
        WriteConstants("MEDIA_GIT_ENABLED=false");
        var (configuration, configurationProvider) = CreateConfiguration();
        var logger = new RecordingLogger<ConstantsProvider>();
        var source = new FakeOverrideSource
        {
            Values = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["MEDIA_GIT_ENABLED"] = Value,
            },
        };
        using var provider = CreateProvider(configuration, configurationProvider, source, logger);

        await provider.StartAsync(TestContext.Current.CancellationToken);

        try
        {
            provider.Apply("MEDIA_GIT_ENABLED", Value, "updated");

            Assert.Equal(Value, configuration["MediaGit:Enabled"]);
            Assert.DoesNotContain(
                logger.Messages,
                message => message.Contains(Value, StringComparison.Ordinal)
            );
        }
        finally
        {
            await provider.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    private string WriteConstants(params string[] lines)
    {
        var path = Path.Combine(_root.FullName, ConstantsFileName);
        File.WriteAllLines(path, lines);
        return path;
    }

    private (
        IConfigurationRoot Configuration,
        ConstantsConfigurationProvider Provider
    ) CreateConfiguration(IDictionary<string, string?>? initialValues = null)
    {
        var configurationProvider = new ConstantsConfigurationProvider();
        var builder = new ConfigurationBuilder();

        if (initialValues is not null)
        {
            builder.AddInMemoryCollection(initialValues);
        }

        builder.Add(new ConstantsConfigurationSource(configurationProvider));

        return (builder.Build(), configurationProvider);
    }

    private ConstantsProvider CreateProvider(
        IConfiguration configuration,
        ConstantsConfigurationProvider configurationProvider,
        IConstantsOverrideSource overrideSource,
        ILogger<ConstantsProvider>? logger = null
    ) =>
        new(
            Options.Create(new ConstantsOptions { FileName = ConstantsFileName }),
            configurationProvider,
            configuration,
            new TestHostEnvironment(_root.FullName),
            [overrideSource],
            logger ?? NullLogger<ConstantsProvider>.Instance
        );

    private sealed class MediaGitOptions
    {
        public bool Enabled { get; set; }
    }

    private sealed class TestHostEnvironment(string contentRootPath) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;

        public string ApplicationName { get; set; } = "MARS.Shared.Tests";

        public string ContentRootPath { get; set; } = contentRootPath;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class FakeOverrideSource : IConstantsOverrideSource
    {
        public IReadOnlyDictionary<string, string> Values { get; set; } =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public Exception? Failure { get; set; }

        public Task<IReadOnlyDictionary<string, string>> LoadAsync(
            CancellationToken cancellationToken
        ) => Read();

        public Task<IReadOnlyDictionary<string, string>> RefreshAsync(
            CancellationToken cancellationToken
        ) => Read();

        private Task<IReadOnlyDictionary<string, string>> Read() =>
            Failure is null
                ? Task.FromResult(Values)
                : Task.FromException<IReadOnlyDictionary<string, string>>(Failure);
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        )
        {
            var message = formatter(state, exception);
            Messages.Add(exception is null ? message : $"{message} {exception}");
        }
    }
}
