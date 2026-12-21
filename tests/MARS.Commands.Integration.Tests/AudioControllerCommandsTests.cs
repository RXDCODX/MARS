using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Platform.Infrastructure.Http;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Constants.Platform;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.Commands.Integration.Tests;

public sealed class AudioControllerCommandsTests
{
    [Fact]
    public async Task MuteAndUnmuteCommandsDriveRealAudioController()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AudioControllerHostFixture.StartAsync(cancellationToken);
        var client = host.CreateClient();

        var muteResult = await new mutesound_command(client).ExecuteAsync(
            [],
            MARS.Commands.Application.Services.Entitys.Platform.Api,
            cancellationToken
        );

        Assert.True(muteResult.Success, muteResult.Text);
        Assert.Contains("2", muteResult.Text);
        Assert.Contains("obs64", host.Mixer.LastExcludedProcessNames);
        Assert.Contains("obs32", host.Mixer.LastExcludedProcessNames);
        Assert.Contains("obs-browser-page", host.Mixer.LastExcludedProcessNames);

        var unmuteResult = await new unmutesound_command(client).ExecuteAsync(
            [],
            MARS.Commands.Application.Services.Entitys.Platform.Api,
            cancellationToken
        );

        Assert.True(unmuteResult.Success, unmuteResult.Text);
        Assert.Contains("2", unmuteResult.Text);
    }

    [Fact]
    public async Task MuteCommandReportsUnavailableWhenAudioControllerIsDown()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["AudioController:BaseUrl"] = "http://127.0.0.1:1",
                    ["ServiceAuth:ApiKey"] = "test-key",
                }
            )
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.Configure<ServiceAuthOptions>(
            configuration.GetSection(ServiceAuthOptionsConstants.SectionName)
        );
        services.AddMarsAudioControllerClient(configuration);
        await using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IAudioControllerClient>();

        var result = await new mutesound_command(client).ExecuteAsync(
            [],
            MARS.Commands.Application.Services.Entitys.Platform.Api,
            cancellationToken
        );

        Assert.False(result.Success);
        Assert.Equal(CommandErrorCode.TargetUnreachable, result.ErrorCode);
    }
}
