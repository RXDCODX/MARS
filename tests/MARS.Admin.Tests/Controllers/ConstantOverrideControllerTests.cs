using MARS.Admin.Api.Contracts;
using MARS.Admin.Api.Controllers;
using MARS.Admin.Api.Services;
using MARS.Admin.Domain.Entities;
using MARS.Admin.Tests.Services;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Wolverine;

namespace MARS.Admin.Tests.Controllers;

/// <summary>
/// Переопределения констант: каталог из <c>.constants</c> плюс база, запись,
/// удаление и публикация события изменения.
/// </summary>
public sealed class ConstantOverrideControllerTests : IDisposable
{
    private readonly AdminDbContextFactory _factory = new();
    private readonly string _constantsPath;
    private readonly List<ConstantOverrideChangedEvent> _published = [];
    private readonly Mock<IMessageBus> _bus = new();

    public ConstantOverrideControllerTests()
    {
        _constantsPath = Path.Combine(
            Path.GetTempPath(),
            $"mars-constants-{Guid.NewGuid():N}.constants"
        );
        File.WriteAllLines(
            _constantsPath,
            [
                "# Значение для тестов.",
                "# Где в C#: src/MARS.Test/Options.cs: Options.Value",
                "TEST_KEY=default-value",
                "# Второй ключ.",
                "# Где в C#: нет объявления (используется в compose/скриптах)",
                "SECOND_KEY=second",
            ]
        );

        _bus.Setup(instance =>
                instance.PublishAsync(It.IsAny<object>(), It.IsAny<DeliveryOptions>())
            )
            .Returns(ValueTask.CompletedTask)
            .Callback(
                (object message, DeliveryOptions? _) =>
                {
                    if (message is ConstantOverrideChangedEvent change)
                    {
                        _published.Add(change);
                    }
                }
            );
    }

    [Fact]
    public async Task CatalogMergesFileDefaultsWithOverridesAndMarksOrphans()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var controller = CreateController();
        await controller.Upsert(
            new UpsertConstantOverrideRequest
            {
                Key = "TEST_KEY",
                Value = "override",
                Description = "правка",
            },
            cancellationToken
        );

        await using (var dbContext = await _factory.CreateDbContextAsync(cancellationToken))
        {
            await dbContext.ConstantOverrides.AddAsync(
                new ConstantOverride
                {
                    Key = "LEGACY_KEY",
                    Value = "legacy",
                    Description = "старый ключ",
                    UpdatedAt = DateTime.UtcNow,
                },
                cancellationToken
            );
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var result = await controller.GetCatalog(cancellationToken);
        var payload = Payload(result);
        var byKey = payload.Data.ToDictionary(entry => entry.Key, StringComparer.Ordinal);

        Assert.True(payload.Success);
        Assert.Equal("default-value", byKey["TEST_KEY"].Value);
        Assert.Equal("override", byKey["TEST_KEY"].OverrideValue);
        Assert.Equal("Значение для тестов.", byKey["TEST_KEY"].Description);
        Assert.Equal("src/MARS.Test/Options.cs: Options.Value", byKey["TEST_KEY"].CsharpReference);
        Assert.False(byKey["TEST_KEY"].Orphan);
        Assert.Null(byKey["SECOND_KEY"].OverrideValue);
        Assert.True(byKey["LEGACY_KEY"].Orphan);
        Assert.Null(byKey["LEGACY_KEY"].Value);
        Assert.Equal("legacy", byKey["LEGACY_KEY"].OverrideValue);
    }

    [Fact]
    public async Task UpsertCreatesThenUpdatesAndPublishesEachChange()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var controller = CreateController();

        var created = await controller.Upsert(
            new UpsertConstantOverrideRequest
            {
                Key = "TEST_KEY",
                Value = "v1",
                Description = "первое",
            },
            cancellationToken
        );
        var updated = await controller.Upsert(
            new UpsertConstantOverrideRequest
            {
                Key = "TEST_KEY",
                Value = "v2",
                Description = "второе",
            },
            cancellationToken
        );

        Assert.True(Payload(created).Success);
        Assert.True(Payload(updated).Success);
        Assert.Equal(2, _published.Count);
        Assert.All(_published, change => Assert.Equal("updated", change.ChangeKind));
        Assert.Equal("v1", _published[0].Value);
        Assert.Equal("v2", _published[1].Value);

        var stored = await ReadOverrideAsync("TEST_KEY", cancellationToken);
        Assert.NotNull(stored);
        Assert.Equal("v2", stored.Value);
        Assert.Equal("второе", stored.Description);
    }

    [Fact]
    public async Task PatchValueCreatesForKnownKeyAndRejectsUnknownKey()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var controller = CreateController();

        var created = await controller.UpdateValue(
            "TEST_KEY",
            new UpdateValueRequest { Value = "patched" },
            cancellationToken
        );
        var updated = await controller.UpdateValue(
            "TEST_KEY",
            new UpdateValueRequest { Value = "patched-again" },
            cancellationToken
        );
        var rejected = await controller.UpdateValue(
            "NOT_IN_FILE",
            new UpdateValueRequest { Value = "x" },
            cancellationToken
        );

        Assert.True(Payload(created).Success);
        Assert.True(Payload(updated).Success);
        Assert.False(Payload(rejected).Success);
        Assert.Equal(
            "patched-again",
            (await ReadOverrideAsync("TEST_KEY", cancellationToken))!.Value
        );
    }

    [Fact]
    public async Task UpsertUnknownKeyIsRejectedWithoutEvent()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var controller = CreateController();

        var result = await controller.Upsert(
            new UpsertConstantOverrideRequest { Key = "NOT_IN_FILE", Value = "x" },
            cancellationToken
        );

        Assert.False(Payload(result).Success);
        Assert.Empty(_published);
        Assert.Null(await ReadOverrideAsync("NOT_IN_FILE", cancellationToken));
    }

    [Fact]
    public async Task DeleteRemovesOverrideAndPublishesDeletedEvent()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var controller = CreateController();
        await controller.Upsert(
            new UpsertConstantOverrideRequest { Key = "TEST_KEY", Value = "v" },
            cancellationToken
        );

        var result = await controller.Delete("TEST_KEY", cancellationToken);

        Assert.True(PayloadResult(result).Success);
        Assert.Null(await ReadOverrideAsync("TEST_KEY", cancellationToken));
        Assert.Equal("deleted", _published[^1].ChangeKind);
        Assert.Equal("TEST_KEY", _published[^1].Key);
    }

    [Fact]
    public async Task PublishFailureDoesNotFailSavedMutation()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var failingBus = new Mock<IMessageBus>();
        failingBus
            .Setup(instance =>
                instance.PublishAsync(It.IsAny<object>(), It.IsAny<DeliveryOptions>())
            )
            .Returns(
                (object _, DeliveryOptions? _) =>
                    ValueTask.FromException(new InvalidOperationException("брокер недоступен"))
            );
        var controller = CreateController(failingBus);

        var result = await controller.Upsert(
            new UpsertConstantOverrideRequest { Key = "TEST_KEY", Value = "saved" },
            cancellationToken
        );

        Assert.True(Payload(result).Success);
        Assert.Equal("saved", (await ReadOverrideAsync("TEST_KEY", cancellationToken))!.Value);
    }

    [Fact]
    public async Task EmptyKeyIsRejectedEverywhere()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var controller = CreateController();

        Assert.False(Payload(await controller.Get(" ", cancellationToken)).Success);
        Assert.False(
            Payload(
                await controller.Upsert(
                    new UpsertConstantOverrideRequest { Key = " " },
                    cancellationToken
                )
            ).Success
        );
        Assert.False(PayloadResult(await controller.Delete(" ", cancellationToken)).Success);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task EmptyValueIsRejectedForUpsertAndPatch(string? value)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var controller = CreateController();

        var upsert = await controller.Upsert(
            new UpsertConstantOverrideRequest { Key = "TEST_KEY", Value = value },
            cancellationToken
        );
        var patch = await controller.UpdateValue(
            "TEST_KEY",
            new UpdateValueRequest { Value = value! },
            cancellationToken
        );

        Assert.False(Payload(upsert).Success);
        Assert.False(Payload(patch).Success);
        Assert.Empty(_published);
        Assert.Null(await ReadOverrideAsync("TEST_KEY", cancellationToken));
    }

    [Fact]
    public async Task GetReturnsFileDefaultWhenOverrideDoesNotExist()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var controller = CreateController();

        var payload = Payload(await controller.Get("TEST_KEY", cancellationToken));

        Assert.True(payload.Success);
        Assert.NotNull(payload.Data);
        Assert.Equal("TEST_KEY", payload.Data.Key);
        Assert.Equal("default-value", payload.Data.Value);
        Assert.Equal("Значение по умолчанию из .constants", payload.Data.Description);
    }

    [Fact]
    public async Task GetReturnsStoredOverrideWhenItExists()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var controller = CreateController();
        await controller.Upsert(
            new UpsertConstantOverrideRequest { Key = "TEST_KEY", Value = "override" },
            cancellationToken
        );

        var payload = Payload(await controller.Get("TEST_KEY", cancellationToken));

        Assert.True(payload.Success);
        Assert.Equal("override", payload.Data!.Value);
    }

    [Fact]
    public async Task MissingConstantsFileYieldsEmptyCatalogAndRejectsUnknownKey()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var controller = CreateController(
            constantsFileName: $"missing-{Guid.NewGuid():N}.constants"
        );

        var catalog = Payload(await controller.GetCatalog(cancellationToken));
        var upsert = await controller.Upsert(
            new UpsertConstantOverrideRequest { Key = "TEST_KEY", Value = "x" },
            cancellationToken
        );

        Assert.True(catalog.Success);
        Assert.DoesNotContain(catalog.Data, entry => entry.Key == "TEST_KEY");
        Assert.All(catalog.Data, entry => Assert.True(entry.Orphan));
        Assert.False(Payload(upsert).Success);
    }

    public void Dispose()
    {
        _factory.Dispose();

        if (File.Exists(_constantsPath))
        {
            File.Delete(_constantsPath);
        }
    }

    private ConstantOverrideController CreateController(
        Mock<IMessageBus>? bus = null,
        string? constantsFileName = null
    )
    {
        var overrides = new ConstantOverrideAdminService(
            _factory,
            Mock.Of<IBusinessActivityLogger>(),
            Options.Create(new ConstantsOptions { FileName = constantsFileName ?? _constantsPath }),
            NullLogger<ConstantOverrideAdminService>.Instance,
            (bus ?? _bus).Object
        );

        return new ConstantOverrideController(
            _factory,
            overrides,
            NullLogger<ConstantOverrideController>.Instance
        );
    }

    private async Task<ConstantOverride?> ReadOverrideAsync(
        string key,
        CancellationToken cancellationToken
    )
    {
        await using var dbContext = await _factory.CreateDbContextAsync(cancellationToken);

        return await dbContext
            .ConstantOverrides.AsNoTracking()
            .SingleOrDefaultAsync(entry => entry.Key == key, cancellationToken);
    }

    private static AdminOperationResult<TData> Payload<TData>(
        ActionResult<AdminOperationResult<TData>> result
    )
    {
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        return Assert.IsType<AdminOperationResult<TData>>(ok.Value);
    }

    private static AdminOperationResult PayloadResult(ActionResult<AdminOperationResult> result)
    {
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        return Assert.IsType<AdminOperationResult>(ok.Value);
    }
}
