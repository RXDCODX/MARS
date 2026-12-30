using System.Text;
using MARS.Platform.Infrastructure.Hosting.Swagger;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.Swagger;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace MARS.Platform.Tests;

public class SwaggerSchemaExporterTests
{
    [Fact]
    public void ParseOutputDirectory_NoFlag_ReturnsFalseWithoutError()
    {
        var parsed = SwaggerSchemaExporter.TryParseOutputDirectory(
            ["--other", "value"],
            out var outputDirectory,
            out var error
        );

        Assert.False(parsed);
        Assert.Null(outputDirectory);
        Assert.Null(error);
    }

    [Fact]
    public void ParseOutputDirectory_WithDirectory_ReturnsFullPath()
    {
        var parsed = SwaggerSchemaExporter.TryParseOutputDirectory(
            ["--generate-api", "api-out"],
            out var outputDirectory,
            out var error
        );

        Assert.True(parsed);
        Assert.Equal(Path.GetFullPath("api-out"), outputDirectory);
        Assert.Null(error);
    }

    [Theory]
    [InlineData("--generate-api")]
    [InlineData("--generate-api", "")]
    [InlineData("--generate-api", "   ")]
    public void ParseOutputDirectory_MissingDirectory_ReturnsError(params string[] args)
    {
        var parsed = SwaggerSchemaExporter.TryParseOutputDirectory(
            args,
            out var outputDirectory,
            out var error
        );

        Assert.False(parsed);
        Assert.Null(outputDirectory);
        Assert.Contains("--generate-api", error);
    }

    [Fact]
    public void ParseOutputDirectory_InvalidPath_ReturnsError()
    {
        var parsed = SwaggerSchemaExporter.TryParseOutputDirectory(
            ["--generate-api", "bad\0path"],
            out var outputDirectory,
            out var error
        );

        Assert.False(parsed);
        Assert.Null(outputDirectory);
        Assert.Contains("Invalid output directory", error);
        Assert.Contains("--generate-api", error);
    }

    [Fact]
    public async Task TryRunAsync_InvalidPath_ReturnsOneWithError()
    {
        var ct = TestContext.Current.CancellationToken;
        var services = CreateServices(includeHubs: false);
        var output = new StringWriter();
        var error = new StringWriter();

        var exitCode = await SwaggerSchemaExporter.TryRunAsync(
            ["--generate-api", "bad\0path"],
            services,
            output,
            error,
            ct
        );

        Assert.Equal(1, exitCode);
        Assert.Empty(output.ToString());
        Assert.Contains("Invalid output directory", error.ToString());
    }

    [Fact]
    public async Task ExportAsync_WithoutHubs_WritesOnlyV1()
    {
        var ct = TestContext.Current.CancellationToken;
        var outputDirectory = CreateTempDirectory();
        try
        {
            var services = CreateServices(includeHubs: false);

            var files = await SwaggerSchemaExporter.ExportAsync(services, outputDirectory, ct);

            Assert.Equal([Path.Combine(outputDirectory, "swagger_v1.json")], files);
            Assert.True(File.Exists(Path.Combine(outputDirectory, "swagger_v1.json")));
            Assert.False(File.Exists(Path.Combine(outputDirectory, "swagger_hubs.json")));
            var bytes = await File.ReadAllBytesAsync(
                Path.Combine(outputDirectory, "swagger_v1.json"),
                ct
            );
            Assert.False(bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble));
            Assert.Contains("\"title\": \"v1\"", Encoding.UTF8.GetString(bytes));
        }
        finally
        {
            Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task ExportAsync_WithHubs_WritesV1AndHubs()
    {
        var ct = TestContext.Current.CancellationToken;
        var outputDirectory = CreateTempDirectory();
        try
        {
            var services = CreateServices(includeHubs: true);

            var files = await SwaggerSchemaExporter.ExportAsync(services, outputDirectory, ct);

            Assert.Equal(
                [
                    Path.Combine(outputDirectory, "swagger_v1.json"),
                    Path.Combine(outputDirectory, "swagger_hubs.json"),
                ],
                files
            );
            Assert.Contains("\"title\": \"hubs\"", await File.ReadAllTextAsync(files[1], ct));
        }
        finally
        {
            Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task TryRunAsync_ValidArguments_WritesFilesAndReturnsZero()
    {
        var ct = TestContext.Current.CancellationToken;
        var tempDirectory = CreateTempDirectory();
        var outputDirectory = Path.Combine(tempDirectory, "nested", "schemas");
        try
        {
            var services = CreateServices(includeHubs: true);
            var output = new StringWriter();
            var error = new StringWriter();

            var exitCode = await SwaggerSchemaExporter.TryRunAsync(
                ["--generate-api", outputDirectory],
                services,
                output,
                error,
                ct
            );

            Assert.Equal(0, exitCode);
            Assert.Empty(error.ToString());
            Assert.True(File.Exists(Path.Combine(outputDirectory, "swagger_v1.json")));
            Assert.True(File.Exists(Path.Combine(outputDirectory, "swagger_hubs.json")));
            Assert.Contains("swagger_v1.json", output.ToString());
            Assert.Contains("swagger_hubs.json", output.ToString());
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task TryRunAsync_NoFlag_ReturnsNull()
    {
        var ct = TestContext.Current.CancellationToken;
        var services = CreateServices(includeHubs: false);
        var output = new StringWriter();
        var error = new StringWriter();

        var exitCode = await SwaggerSchemaExporter.TryRunAsync(
            ["--urls", "http://localhost:0"],
            services,
            output,
            error,
            ct
        );

        Assert.Null(exitCode);
        Assert.Empty(output.ToString());
        Assert.Empty(error.ToString());
    }

    [Fact]
    public async Task TryRunAsync_MissingDirectory_ReturnsOneWithError()
    {
        var ct = TestContext.Current.CancellationToken;
        var services = CreateServices(includeHubs: false);
        var output = new StringWriter();
        var error = new StringWriter();

        var exitCode = await SwaggerSchemaExporter.TryRunAsync(
            ["--generate-api"],
            services,
            output,
            error,
            ct
        );

        Assert.Equal(1, exitCode);
        Assert.Empty(output.ToString());
        Assert.Contains("--generate-api", error.ToString());
    }

    [Fact]
    public async Task TryRunAsync_ProviderFailure_ReturnsOneWithError()
    {
        var ct = TestContext.Current.CancellationToken;
        var outputDirectory = CreateTempDirectory();
        try
        {
            var services = new ServiceCollection()
                .AddSingleton<ISwaggerProvider>(new ThrowingSwaggerProvider())
                .BuildServiceProvider();
            var output = new StringWriter();
            var error = new StringWriter();

            var exitCode = await SwaggerSchemaExporter.TryRunAsync(
                ["--generate-api", outputDirectory],
                services,
                output,
                error,
                ct
            );

            Assert.Equal(1, exitCode);
            Assert.Empty(output.ToString());
            Assert.Contains("boom", error.ToString());
        }
        finally
        {
            Directory.Delete(outputDirectory, recursive: true);
        }
    }

    private static ServiceProvider CreateServices(bool includeHubs)
    {
        var services = new ServiceCollection();
        services.AddSingleton<ISwaggerProvider>(new FakeSwaggerProvider());
        services.Configure<SwaggerGeneratorOptions>(options =>
        {
            options.SwaggerDocs.Add("v1", new OpenApiInfo { Title = "v1", Version = "v1" });
            if (includeHubs)
            {
                options.SwaggerDocs.Add("hubs", new OpenApiInfo { Title = "hubs", Version = "v1" });
            }
        });
        return services.BuildServiceProvider();
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            "mars-swagger-exporter-tests",
            Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(path);
        return path;
    }

    private sealed class FakeSwaggerProvider : ISwaggerProvider
    {
        public OpenApiDocument GetSwagger(
            string documentName,
            string? host = null,
            string? basePath = null
        )
        {
            return new OpenApiDocument
            {
                Info = new OpenApiInfo { Title = documentName, Version = "v1" },
            };
        }
    }

    private sealed class ThrowingSwaggerProvider : ISwaggerProvider
    {
        public OpenApiDocument GetSwagger(
            string documentName,
            string? host = null,
            string? basePath = null
        )
        {
            throw new InvalidOperationException("boom");
        }
    }
}
