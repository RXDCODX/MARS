using MARS.Shared.Constants.Telegram;

namespace MARS.Shared.Constants.Telegram;

public static class MessageChunkerConstants
{
    /// <summary>Ограничение Telegram на длину текста сообщения (символы UTF-16).</summary>
    public const int MaxMessageLength = 4096;

    /// <summary>Максимальное число частей по умолчанию.</summary>
    public const int DefaultMaxChunks = 3;
}
