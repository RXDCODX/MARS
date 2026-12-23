using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Провайдер констант для тестов: значение можно поменять между вызовами и
/// убедиться, что потребитель читает его заново, а не запомнил в конструкторе.
/// </summary>
internal sealed class FakeConstantsProvider : IConstantsProvider
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, string> Values => _values;

    public event Action? Changed;

    public string? Get(string key) => _values.GetValueOrDefault(key);

    public void Set(string key, string value)
    {
        _values[key] = value;
        Changed?.Invoke();
    }
}
