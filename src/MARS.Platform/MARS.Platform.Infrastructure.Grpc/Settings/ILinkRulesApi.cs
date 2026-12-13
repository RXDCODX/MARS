namespace MARS.Platform.Infrastructure.Grpc.Settings;

public interface ILinkRulesApi
{
    Task<LinkRulesSnapshot> GetLinkRulesAsync(CancellationToken cancellationToken = default);
}
