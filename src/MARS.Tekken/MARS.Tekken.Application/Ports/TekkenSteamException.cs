namespace MARS.Tekken.Application.Ports;

public sealed class TekkenSteamException(string message) : Exception(message);
