using MARS.Steam.Application.Models;
using MARS.Steam.Domain.Entities;

namespace MARS.Steam.Application.Services;

/// <summary>Состояние цели для хаба и <c>GET state</c>.</summary>
public interface ISteamTargetStateFactory
{
    SteamTargetStateDto Create(SteamTarget target);
}
