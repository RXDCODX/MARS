using System.Security.Claims;
using Microsoft.AspNetCore.Http.Connections.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;

namespace MARS.Steam.Tests.Fakes;

/// <summary>Контекст подключения SignalR для теста хаба.</summary>
internal sealed class FakeHubCallerContext(CancellationToken connectionAborted) : HubCallerContext
{
    public override string ConnectionId => "connection-1";

    public override string? UserIdentifier => null;

    public override ClaimsPrincipal? User => null;

    public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();

    public override IFeatureCollection Features { get; } = new FeatureCollection();

    public override CancellationToken ConnectionAborted { get; } = connectionAborted;

    public override void Abort() { }
}
