using Microsoft.Playwright;

namespace MARS.ClientUi.Tests;

/// <summary>
/// Фикстура на весь набор: один браузер, один стенд.
/// </summary>
/// <remarks>
/// Каждый класс с этой коллекцией обязан иметь <c>[Trait("Shard", "A")]</c>
/// или <c>[Trait("Shard", "B")]</c>: CI запускает тесты двумя контейнерами по
/// этим trait'ам, и класс без trait'а не попадёт ни в один шард.
/// </remarks>
[CollectionDefinition(Name)]
public sealed class ClientUiCollection : ICollectionFixture<ClientUiFixture>
{
    public const string Name = "client-ui";
}
