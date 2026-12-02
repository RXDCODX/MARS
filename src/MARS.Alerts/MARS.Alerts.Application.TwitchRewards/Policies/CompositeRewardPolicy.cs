using MARS.Alerts.Application.TwitchRewards.Handlers;
using MARS.Shared.Contracts.Messaging;

namespace MARS.Alerts.Application.TwitchRewards.Policies;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class CompositeRewardPolicy(params IRewardActivationPolicy[] policies)
    : IRewardActivationPolicy
{
    public IReadOnlyList<IRewardActivationPolicy> Policies => policies;

    public async ValueTask<bool> IsActiveAsync(
        RewardRedeemedEvent reward,
        CancellationToken cancellationToken
    )
    {
        foreach (var policy in policies)
        {
            if (!await policy.IsActiveAsync(reward, cancellationToken))
            {
                return false;
            }
        }

        return true;
    }

    public async ValueTask<bool> IsActiveForSchedulingAsync(CancellationToken cancellationToken)
    {
        foreach (var policy in policies.Where(p => !p.IsStateful))
        {
            if (!await policy.IsActiveForSchedulingAsync(cancellationToken))
            {
                return false;
            }
        }

        return true;
    }
}
