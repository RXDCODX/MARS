using MARS.TestKit.Hosting;

namespace MARS.TTS.Integration.Tests;

public sealed class HostStartupTests
{
    [Fact]
    public async Task RealHostStartsAndAnswersHealth()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var assetsRoot = Path.Combine(
            Path.GetTempPath(),
            "mars-tts-test-" + Guid.NewGuid().ToString("N")
        );
        CreateTtsAssets(assetsRoot);
        try
        {
            await using var scenario = await ServiceHostScenario.StartAsync(
                "src/MARS.TTS/MARS.TTS.Host/MARS.TTS.Host.csproj",
                usesDatabase: false,
                connectionName: null,
                usesRabbitMq: true,
                extraArguments: ["--Tts:AssetsRoot=" + assetsRoot],
                cancellationToken: cancellationToken
            );
            using var http = new HttpClient { BaseAddress = scenario.BaseAddress };

            using var root = await http.GetAsync("health/live", cancellationToken);
            var body = await root.Content.ReadAsStringAsync(cancellationToken);

            Assert.True(root.IsSuccessStatusCode, body);
            Assert.True(await scenario.IsReadyAsync(cancellationToken), body);
        }
        finally
        {
            if (Directory.Exists(assetsRoot))
            {
                Directory.Delete(assetsRoot, recursive: true);
            }
        }
    }

    private static void CreateTtsAssets(string root)
    {
        var onnx = Path.Combine(root, "onnx");
        Directory.CreateDirectory(onnx);
        File.WriteAllText(Path.Combine(onnx, "tts.json"), "{}");
        File.WriteAllText(Path.Combine(onnx, "unicode_indexer.json"), "{}");
        foreach (
            var model in new[]
            {
                "duration_predictor.onnx",
                "text_encoder.onnx",
                "vector_estimator.onnx",
                "vocoder.onnx",
            }
        )
        {
            File.WriteAllBytes(Path.Combine(onnx, model), new byte[2048]);
        }
        var styles = Path.Combine(root, "voice_styles");
        Directory.CreateDirectory(styles);
        foreach (var style in new[] { "M1", "M2", "M3", "M4", "M5", "F1", "F2", "F3", "F4", "F5" })
        {
            File.WriteAllText(Path.Combine(styles, style + ".json"), "{}");
        }
    }
}
