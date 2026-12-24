namespace MARS.Shared.Constants.YouTube;

/// <summary>
/// Ключи прав (GM_* API) userscript, которые браузер сообщает backend в heartbeat.
/// </summary>
public static class UserscriptCapabilityConstants
{
    public const string GmCookie = "gm-cookie";
    public const string GmXmlHttpRequest = "gm-xmlhttp-request";
    public const string GmGetValue = "gm-get-value";
    public const string GmSetValue = "gm-set-value";
    public const string GmNotification = "gm-notification";
    public const string GmRegisterMenuCommand = "gm-register-menu-command";
    public const string UnsafeWindow = "unsafe-window";

    public static readonly IReadOnlyList<string> All =
    [
        GmCookie,
        GmXmlHttpRequest,
        GmGetValue,
        GmSetValue,
        GmNotification,
        GmRegisterMenuCommand,
        UnsafeWindow,
    ];

    public static readonly IReadOnlyList<string> Required =
    [
        GmCookie,
        GmXmlHttpRequest,
        GmGetValue,
        GmSetValue,
    ];
}
