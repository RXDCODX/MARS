using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.Swagger;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace MARS.Platform.Infrastructure.Hosting.Swagger;

/// <summary>
/// Офлайн-экспорт OpenAPI-документов сервиса по флагу <c>--generate-api</c>.
/// </summary>
public static class SwaggerSchemaExporter
{
    private const string GenerateApiFlag = "--generate-api";
    private const string ApiDocumentName = "v1";
    private const string HubsDocumentName = "hubs";

    /// <summary>
    /// Выполняет офлайн-экспорт, если флаг присутствует, и завершает процесс с
    /// полученным кодом выхода. Без флага ничего не делает.
    /// </summary>
    public static void ExitIfRequested(IServiceProvider services)
    {
        var exitCode = TryRunAsync(
                Environment.GetCommandLineArgs()[1..],
                services,
                Console.Out,
                Console.Error
            )
            .GetAwaiter()
            .GetResult();
        if (exitCode is int code)
        {
            Environment.Exit(code);
        }
    }

    /// <summary>
    /// Выполняет офлайн-экспорт, если флаг присутствует в аргументах.
    /// Возвращает код выхода для CLI-режима или <c>null</c>, если флага нет.
    /// </summary>
    public static async Task<int?> TryRunAsync(
        string[] args,
        IServiceProvider services,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken = default
    )
    {
        if (!TryParseOutputDirectory(args, out var outputDirectory, out var parseError))
        {
            if (parseError is null)
            {
                return null;
            }

            await error.WriteLineAsync(parseError);
            return 1;
        }

        try
        {
            var files = await ExportAsync(services, outputDirectory!, cancellationToken);
            foreach (var file in files)
            {
                await output.WriteLineAsync($"OpenAPI schema generated: {file}");
            }

            return 0;
        }
        catch (Exception ex)
        {
            await error.WriteLineAsync($"OpenAPI generation failed: {ex.Message}");
            return 1;
        }
    }

    /// <summary>
    /// Разбирает каталог после <c>--generate-api</c>.
    /// Возвращает <c>false</c> и <c>error = null</c>, если флага нет.
    /// </summary>
    public static bool TryParseOutputDirectory(
        string[] args,
        out string? outputDirectory,
        out string? error
    )
    {
        outputDirectory = null;
        error = null;

        var index = Array.IndexOf(args, GenerateApiFlag);
        if (index < 0)
        {
            return false;
        }

        if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]))
        {
            error = $"Missing output directory after {GenerateApiFlag}.";
            return false;
        }

        try
        {
            outputDirectory = Path.GetFullPath(args[index + 1]);
        }
        catch (Exception ex)
        {
            error = $"Invalid output directory after {GenerateApiFlag}: {ex.Message}";
            return false;
        }

        return true;
    }

    /// <summary>
    /// Записывает документ <c>v1</c> и, если он зарегистрирован, документ <c>hubs</c>.
    /// </summary>
    public static async Task<IReadOnlyList<string>> ExportAsync(
        IServiceProvider services,
        string outputDirectory,
        CancellationToken cancellationToken = default
    )
    {
        var provider = services.GetRequiredService<ISwaggerProvider>();
        var swaggerOptions = services.GetService<IOptions<SwaggerGeneratorOptions>>()?.Value;

        var documentNames = new List<string> { ApiDocumentName };
        if (swaggerOptions?.SwaggerDocs.ContainsKey(HubsDocumentName) == true)
        {
            documentNames.Add(HubsDocumentName);
        }

        Directory.CreateDirectory(outputDirectory);
        var written = new List<string>();

        foreach (var documentName in documentNames)
        {
            var filePath = Path.Combine(outputDirectory, $"swagger_{documentName}.json");
            var document = provider.GetSwagger(documentName);
            await WriteDocumentAsync(filePath, document, cancellationToken);
            written.Add(filePath);
        }

        return written;
    }

    private static async Task WriteDocumentAsync(
        string filePath,
        OpenApiDocument document,
        CancellationToken cancellationToken
    )
    {
        await using var stream = File.Create(filePath);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        var jsonWriter = new OpenApiJsonWriter(writer);

        document.SerializeAsV3(jsonWriter);
        await writer.FlushAsync(cancellationToken);
    }
}
