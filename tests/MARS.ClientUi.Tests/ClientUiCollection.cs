using Microsoft.Playwright;

namespace MARS.ClientUi.Tests;

/// <summary>
/// Фикстура на весь набор: один браузер, один стенд.
/// </summary>
/// <remarks>
/// Каждый тест с этой коллекцией обязан иметь <c>[Trait("Shard", "A"|"B"|"C")]</c>:
/// CI запускает тесты тремя контейнерами по этим trait'ам, и тест без trait'а
/// не попадёт ни в один шард.
/// </remarks>
[CollectionDefinition(Name)]
public sealed class ClientUiCollection : ICollectionFixture<ClientUiFixture>
{
    public const string Name = "client-ui";
}
