using MARS.Shared.Constants.Admin;

namespace MARS.Shared.Constants.Admin;

public static class LokiOptionsConstants
{
    public const string SectionName = "Loki";

    /// <summary>Имя именованного HttpClient, которым пользуется сервис журнала.</summary>
    public const string HttpClientName = "Loki";

    public const int DefaultQueryTimeoutSeconds = 30;

    public const int MinQueryTimeoutSeconds = 1;

    public const int MaxQueryTimeoutSeconds = 300;
}
