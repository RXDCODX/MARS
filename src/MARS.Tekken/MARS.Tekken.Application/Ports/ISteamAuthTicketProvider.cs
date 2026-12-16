using MARS.Tekken.Application.Models;

namespace MARS.Tekken.Application.Ports;

public interface ISteamAuthTicketProvider
{
    Task<SteamAuthTicket> GetTicketAsync(CancellationToken cancellationToken = default);
}

public sealed class TekkenSteamException(string message) : Exception(message);
