using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Constants.Platform;
using MARS.Shared.Constants.Steam;
using MARS.Steam.Api;

namespace MARS.Steam.Tests;

/// <summary>
/// Имя политики ключа сервиса в Api повторено строкой, потому что Api не может
/// ссылаться на проект платформы. Тест не даёт копии разойтись с оригиналом:
/// иначе контроллер потребовал бы политику, которой нет, и REST молча закрылся
/// бы для Gateway.
/// </summary>
public sealed class SteamApiPoliciesTests
{
    [Fact]
    public void PolicyNameMatchesPlatformConstant() =>
        Assert.Equal(ServiceAuthExtensionsConstants.PolicyName, SteamApiPolicies.ServiceApiKey);
}
