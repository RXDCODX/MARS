using System.Text;
using MARS.Shared.Constants.YouTube;
using MARS.Shared.Contracts.YouTube.Rest;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Services;
using MARS.YouTube.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.YouTube.Tests;

public class CookieUserscriptServiceTests
{
    private readonly InMemoryCookieUserscriptStore _store = new();
    private readonly InMemoryCookieEventStore _eventStore = new();
    private readonly RecordingBusinessActivityLogger _activity = new();
    private readonly ManualTimeProvider _time = new(
        new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero)
    );

    [Fact]
    public async Task EmptyStorageReturnsBuiltinForActiveAndRuntime()
    {
        var service = CreateService();
        var ct = TestContext.Current.CancellationToken;

        var active = await service.GetActiveAsync(ct);
        var runtime = await service.GetRuntimeAsync(ct);

        Assert.True(active.Success);
        Assert.Equal(0, active.Result!.Revision);
        Assert.True(active.Result.IsBuiltin);
        Assert.False(active.Result.IsPinned);
        Assert.Null(active.Result.UpdatedAtUtc);
        Assert.Equal(
            Encoding.UTF8.GetByteCount(UserscriptTemplateConstants.DefaultBody),
            active.Result.SizeBytes
        );
        Assert.Equal(UserscriptTemplateConstants.DefaultBody, active.Result.Content);
        Assert.True(runtime.Success);
        Assert.Equal(0, runtime.Result!.Revision);
        Assert.Equal(UserscriptTemplateConstants.DefaultBody, runtime.Result.Content);
        Assert.Null(runtime.Result.UpdatedAtUtc);
    }

    [Fact]
    public async Task SaveCreatesRevisionAndUpdatesActiveRuntimeAndList()
    {
        var service = CreateService();
        var ct = TestContext.Current.CancellationToken;

        var saved = await service.SaveAsync("console.log('v1');", ct);
        var active = await service.GetActiveAsync(ct);
        var runtime = await service.GetRuntimeAsync(ct);
        var revisions = await service.ListRevisionsAsync(ct);
        var history = await service.GetRevisionAsync(1, ct);

        Assert.True(saved.Success);
        Assert.Equal(1, saved.Result!.Revision);
        Assert.False(saved.Result.IsBuiltin);
        Assert.False(saved.Result.IsPinned);
        Assert.Equal(_time.GetUtcNow(), saved.Result.UpdatedAtUtc);
        Assert.Equal(Encoding.UTF8.GetByteCount("console.log('v1');"), saved.Result.SizeBytes);
        Assert.Equal(saved.Result, active.Result);
        Assert.Equal(1, runtime.Result!.Revision);
        Assert.Equal("console.log('v1');", runtime.Result.Content);
        Assert.Equal(_time.GetUtcNow(), runtime.Result.UpdatedAtUtc);
        var revision = Assert.Single(revisions.Result!);
        Assert.True(revision.IsActive);
        Assert.Equal(1, revision.Revision);
        Assert.Equal("console.log('v1');", history.Result!.Content);

        var eventRow = Assert.Single(_eventStore.Events);
        Assert.Equal("script", eventRow.Source);
        Assert.Equal("userscript-saved", eventRow.Action);
        Assert.Equal("succeeded", eventRow.Outcome);
        Assert.Equal("info", eventRow.Level);
        Assert.Equal(1, eventRow.Revision);
        Assert.Contains(_activity.Activities, item => item.Action == "userscript-saved");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \r\n\t")]
    public async Task SaveRejectsWhitespaceContent(string? content)
    {
        var service = CreateService();

        var result = await service.SaveAsync(content, TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
        Assert.Empty(_store.Rows);
    }

    [Fact]
    public async Task SaveRejectsOversizeAndInvalidUtf16()
    {
        var service = CreateService();
        var ct = TestContext.Current.CancellationToken;

        var tooBig = await service.SaveAsync(new string('a', UserscriptPolicy.MaxBytes + 1), ct);
        var invalid = await service.SaveAsync("ok\uD800", ct);
        var exact = await service.SaveAsync(new string('a', UserscriptPolicy.MaxBytes), ct);

        Assert.False(tooBig.Success);
        Assert.Contains("128", tooBig.ErrorMessage!, StringComparison.Ordinal);
        Assert.False(invalid.Success);
        Assert.Contains("UTF-8", invalid.ErrorMessage!, StringComparison.Ordinal);
        Assert.True(exact.Success);
        Assert.Equal(UserscriptPolicy.MaxBytes, exact.Result!.SizeBytes);
    }

    [Fact]
    public async Task SavePinsRestoresResetsAndPrunesUnpinnedRevisions()
    {
        var service = CreateService();
        var ct = TestContext.Current.CancellationToken;

        await service.SaveAsync("v1", ct);
        var pin = await service.SetPinnedAsync(1, pinned: true, ct);
        Assert.True(pin.Success);
        Assert.True(pin.Result!.IsPinned);
        Assert.True(pin.Result.IsActive);

        for (var revision = 2; revision <= 12; revision++)
        {
            var saved = await service.SaveAsync($"v{revision}", ct);
            Assert.True(saved.Success);
            Assert.Equal(revision, saved.Result!.Revision);
        }

        Assert.Equal(11, _store.Rows.Count);
        Assert.Contains(_store.Rows, item => item.Revision == 1 && item.IsPinned);
        Assert.DoesNotContain(_store.Rows, item => item.Revision == 2);
        var pruneEvents = _eventStore
            .Events.Where(item => item.Action == "userscript-pruned")
            .ToList();
        Assert.Contains(pruneEvents, item => item.Revision == 2);

        var restored = await service.RestoreAsync(1, ct);
        Assert.True(restored.Success);
        Assert.Equal(13, restored.Result!.Revision);
        Assert.Equal("v1", restored.Result.Content);
        Assert.False(restored.Result.IsPinned);

        var reset = await service.ResetAsync(ct);
        Assert.True(reset.Success);
        Assert.Equal(14, reset.Result!.Revision);
        Assert.False(reset.Result.IsBuiltin);
        Assert.Equal(UserscriptTemplateConstants.DefaultBody, reset.Result.Content);

        var unpin = await service.SetPinnedAsync(1, pinned: false, ct);
        Assert.True(unpin.Success);
        Assert.False(unpin.Result!.IsPinned);
        Assert.Equal(11, _store.Rows.Count);

        var list = await service.ListRevisionsAsync(ct);
        Assert.Equal(10, list.Result!.Count);
        Assert.True(list.Result[0].IsActive);
        Assert.Equal(14, list.Result[0].Revision);
        var actions = _eventStore.Events.Select(item => item.Action).ToHashSet();
        Assert.Contains("userscript-pinned", actions);
        Assert.Contains("userscript-unpinned", actions);
        Assert.Contains("userscript-restored", actions);
        Assert.Contains("userscript-reset", actions);
        Assert.Contains(_activity.Activities, item => item.Action == "userscript-restored");
        Assert.Contains(_activity.Activities, item => item.Action == "userscript-unpinned");
    }

    [Fact]
    public async Task MissingRevisionReturnsFailEnvelope()
    {
        var service = CreateService();
        var ct = TestContext.Current.CancellationToken;

        Assert.False((await service.GetRevisionAsync(99, ct)).Success);
        Assert.False((await service.RestoreAsync(99, ct)).Success);
        Assert.False((await service.SetPinnedAsync(99, true, ct)).Success);
    }

    [Fact]
    public async Task StorageFailuresReturnFailEnvelopes()
    {
        _store.FailAll = true;
        var service = CreateService();
        var ct = TestContext.Current.CancellationToken;

        var results = new (bool Success, string? Error)[]
        {
            ToTuple(await service.GetActiveAsync(ct)),
            ToTuple(await service.SaveAsync("content", ct)),
            ToTuple(await service.ResetAsync(ct)),
            ToTuple(await service.ListRevisionsAsync(ct)),
            ToTuple(await service.GetRevisionAsync(1, ct)),
            ToTuple(await service.RestoreAsync(1, ct)),
            ToTuple(await service.SetPinnedAsync(1, true, ct)),
            ToTuple(await service.GetRuntimeAsync(ct)),
        };

        Assert.All(
            results,
            item =>
            {
                Assert.False(item.Success);
                Assert.False(string.IsNullOrWhiteSpace(item.Error));
            }
        );
    }

    [Fact]
    public async Task MissingPinTargetAndEventStoreFailureDoNotBreakSaves()
    {
        _eventStore.FailAdds = true;
        var service = CreateService();
        var ct = TestContext.Current.CancellationToken;

        var saved = await service.SaveAsync("content", ct);
        var missingPin = await service.SetPinnedAsync(50, true, ct);

        Assert.True(saved.Success);
        Assert.False(missingPin.Success);
        Assert.Empty(_eventStore.Events);
    }

    [Fact]
    public async Task RestoreCreateFailureReturnsStorageUnavailable()
    {
        var service = CreateService();
        var ct = TestContext.Current.CancellationToken;
        await service.SaveAsync("content", ct);
        _store.FailAll = true;

        var restored = await service.RestoreAsync(1, ct);

        Assert.False(restored.Success);
        Assert.Contains("недоступно", restored.ErrorMessage!, StringComparison.Ordinal);
    }

    private CookieUserscriptService CreateService() =>
        new(
            _store,
            new CookieEventRecorder(_eventStore, NullLogger<CookieEventRecorder>.Instance),
            _activity,
            _time,
            NullLogger<CookieUserscriptService>.Instance
        );

    private static (bool Success, string? Error) ToTuple<T>(
        MARS.Shared.Kernel.OperationResult<T> result
    ) => (result.Success, result.ErrorMessage);
}
