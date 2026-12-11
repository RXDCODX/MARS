namespace MARS.YouTube.Application;

/// <summary>
/// Ошибка выполнения yt-dlp с уже очищенным от секретов описанием.
/// </summary>
public sealed class YtDlpException : Exception
{
    public YtDlpException(YtDlpFailureKind kind, string detail, Exception? innerException = null)
        : base(detail, innerException)
    {
        Kind = kind;
        Detail = detail;
    }

    public YtDlpFailureKind Kind { get; }

    /// <summary>Безопасное для ответа описание: без cookies, proxy и токенов.</summary>
    public string Detail { get; }

    public static YtDlpException ProcessFailed(string detail) =>
        new(YtDlpFailureKind.ProcessFailed, detail);

    public static YtDlpException NotFound(string detail) => new(YtDlpFailureKind.NotFound, detail);

    public static YtDlpException Timeout(string detail) => new(YtDlpFailureKind.Timeout, detail);

    public static YtDlpException InvalidResponse(string detail, Exception? innerException = null) =>
        new(YtDlpFailureKind.InvalidResponse, detail, innerException);

    public static YtDlpException BinaryUnavailable(
        string detail,
        Exception? innerException = null
    ) => new(YtDlpFailureKind.BinaryUnavailable, detail, innerException);
}
