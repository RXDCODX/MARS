namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Стадия живой проверки cookies, на которой получен результат.
/// </summary>
public enum CookieProbeStage
{
    Precheck,
    Reference,
    Canary,
}
