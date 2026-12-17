using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MARS.Commands.Api.Controllers;
using MARS.Commands.Application.Services;
using MARS.Commands.Application.Services.Adapters;
using MARS.Commands.Infrastructure.Services.Adapters;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Kernel.Observability;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace MARS.Commands.Tests.Controllers;

/// <summary>
/// Проверяет права HTTP-выполнения команд: анонимный вызов разрешён для
/// пользовательских команд, а административные команды требуют верный ключ
/// межсервисной аутентификации в заголовке <c>X-Api-Key</c> (или <c>Api-Key</c>).
/// Без ключа или с неверным ключом ответ остаётся 200 с бизнес-отказом
/// <c>NotAllowed</c>, а не 401.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class CommandsControllerAuthorizationTests
{
    private const string ApiKeyHeader = "X-Api-Key";
    private const string KnownApiKey = "test-service-key";

    [Theory]
    [InlineData("X-Api-Key")]
    [InlineData("Api-Key")]
    public async Task ExecuteAdminCommandWithValidServiceApiKeySucceeds(string headerName)
    {
        var client = await StartHostAsync();

        var (status, body) = await ExecuteAsync(client, "systeminfo", headerName, KnownApiKey);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.True(body.GetProperty("success").GetBoolean());
        var commandResult = body.GetProperty("result");
        Assert.True(commandResult.GetProperty("success").GetBoolean());
        Assert.Contains(".NET:", commandResult.GetProperty("text").GetString());
    }

    [Fact]
    public async Task ExecuteAdminCommandWithoutServiceApiKeyIsRejected()
    {
        var client = await StartHostAsync();

        var (status, body) = await ExecuteAsync(client, "systeminfo");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.False(body.GetProperty("success").GetBoolean());
        Assert.Contains("только администраторам", body.GetProperty("errorMessage").GetString());
    }

    [Fact]
    public async Task ExecuteAdminCommandWithWrongServiceApiKeyIsRejected()
    {
        var client = await StartHostAsync();

        var (status, body) = await ExecuteAsync(client, "systeminfo", ApiKeyHeader, "wrong-key");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.False(body.GetProperty("success").GetBoolean());
        Assert.Contains("только администраторам", body.GetProperty("errorMessage").GetString());
    }

    [Fact]
    public async Task ExecuteAdminCommandIsRejectedWhenServiceApiKeyIsNotConfigured()
    {
        var client = await StartHostAsync(apiKey: string.Empty);

        var (status, body) = await ExecuteAsync(client, "systeminfo", ApiKeyHeader, "anything");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.False(body.GetProperty("success").GetBoolean());
        Assert.Contains("только администраторам", body.GetProperty("errorMessage").GetString());
    }

    [Fact]
    public async Task ExecuteUserCommandWorksForAnonymousCallers()
    {
        var client = await StartHostAsync();

        var (status, body) = await ExecuteAsync(client, "help");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.True(body.GetProperty("success").GetBoolean());
        Assert.True(body.GetProperty("result").GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task CommandListingStaysOpenForDiscovery()
    {
        var client = await StartHostAsync();

        var response = await client.GetAsync(
            "/api/Commands/user",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<(HttpStatusCode Status, JsonElement Body)> ExecuteAsync(
        HttpClient client,
        string commandName,
        string? headerName = null,
        string? apiKey = null
    )
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/Commands/{commandName}/execute"
        )
        {
            Content = JsonContent.Create(string.Empty),
        };

        if (headerName is not null && apiKey is not null)
        {
            request.Headers.Add(headerName, apiKey);
        }

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(body);
        return (response.StatusCode, document.RootElement.Clone());
    }

    /// <summary>
    /// Поднимает хост с реальными регистрациями сервиса: иначе тест проверял бы
    /// набор атрибутов, а не поведение схемы аутентификации.
    /// </summary>
    private static async Task<HttpClient> StartHostAsync(string? apiKey = KnownApiKey)
    {
        var builder = WebApplication.CreateBuilder();

        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ServiceAuth:ApiKey"] = apiKey,
                ["RabbitMq:Host"] = string.Empty,
            }
        );

        builder.WebHost.UseTestServer();
        builder.Services.AddControllers().AddApplicationPart(typeof(CommandsController).Assembly);
        builder.Services.AddMarsAuthentication(builder.Configuration);

        // Реальные регистрации из Program.cs: подменять их моками нельзя,
        // тест проверяет связку «маршрут → адаптер → исполнитель», а не атрибут.
        builder.Services.AddSingleton<CommandFactory>();
        builder.Services.AddSingleton<ICommandService, CommandExecutorService>();
        builder.Services.AddHostedService(sp =>
            (CommandExecutorService)sp.GetRequiredService<ICommandService>()
        );
        builder.Services.AddSingleton<ApiCommandService>();
        builder.Services.AddSingleton(Mock.Of<IBusinessActivityLogger>());

        var app = builder.Build();

        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();

        await app.StartAsync(TestContext.Current.CancellationToken);

        return app.GetTestServer().CreateClient();
    }
}
