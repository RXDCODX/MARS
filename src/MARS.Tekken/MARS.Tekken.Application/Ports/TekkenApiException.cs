namespace MARS.Tekken.Application.Ports;

/// <summary>Ошибка Cosmos API с текстом, пригодным для показа администратору.</summary>
public sealed class TekkenApiException(string message) : Exception(message);
