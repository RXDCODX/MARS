namespace MARS.Steam.Api;

/// <summary>
/// Имена политик авторизации API сервиса.
/// </summary>
/// <remarks>
/// Имя политики ключа сервиса задаётся <c>ServiceAuthExtensions.PolicyName</c> в
/// общем проекте платформы. Ссылаться оттуда из Api нельзя: Api не зависит от
/// Infrastructure (это проверяет ProjectLayeringTests), поэтому значение
/// повторено здесь, а совпадение закреплено тестом
/// <c>SteamApiPoliciesTests</c>.
/// </remarks>
public static class SteamApiPolicies
{
    /// <summary>Ключ сервиса: его прокидывает Gateway.</summary>
    public const string ServiceApiKey = "ServiceApiKey";
}
