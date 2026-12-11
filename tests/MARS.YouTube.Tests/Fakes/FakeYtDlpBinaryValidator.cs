using MARS.YouTube.Infrastructure.YtDlp.Binaries;

namespace MARS.YouTube.Tests.Fakes;

internal sealed class FakeYtDlpBinaryValidator : IYtDlpBinaryValidator
{
    public string Version { get; set; } = "2026.01.01";

    public Task<string?> GetVersionAsync(string binaryPath, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(File.Exists(binaryPath) ? Version : null);
}
