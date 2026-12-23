using System.Collections.Generic;
using System.Threading.Tasks;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Contracts.Messaging;

namespace MARS.Shared.Tests.Messaging;

public class ConstantOverrideChangedListenerTests
{
    [Fact]
    public async Task AppliesOverrideFromMessage()
    {
        var applier = new RecordingApplier();
        var listener = new ConstantOverrideChangedListener(applier);

        await listener.Handle(
            new ConstantOverrideChangedEvent
            {
                Key = "MEDIA_GIT_ENABLED",
                Value = "true",
                ChangeKind = "updated",
            },
            TestContext.Current.CancellationToken
        );

        var applied = Assert.Single(applier.Applied);
        Assert.Equal(("MEDIA_GIT_ENABLED", "true", "updated"), applied);
    }

    private sealed class RecordingApplier : IConstantsOverrideApplier
    {
        public List<(string Key, string Value, string ChangeKind)> Applied { get; } = [];

        public void Apply(string key, string value, string changeKind) =>
            Applied.Add((key, value, changeKind));
    }
}
