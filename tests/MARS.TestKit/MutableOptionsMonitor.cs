using System;
using System.Collections.Generic;
using Microsoft.Extensions.Options;

namespace MARS.TestKit;

/// <summary>
/// <see cref="IOptionsMonitor{T}"/> с изменяемым значением: тест меняет
/// <see cref="CurrentValue"/> между вызовами и проверяет, что потребитель читает
/// опции в момент работы, а не запомнил их в конструкторе.
/// </summary>
public sealed class MutableOptionsMonitor<T>(T value) : IOptionsMonitor<T>
{
    private readonly List<Action<T, string?>> _listeners = [];

    public T CurrentValue { get; private set; } = value;

    public T Get(string? name) => CurrentValue;

    public IDisposable? OnChange(Action<T, string?> listener)
    {
        _listeners.Add(listener);
        return null;
    }

    public void Set(T value)
    {
        CurrentValue = value;

        foreach (var listener in _listeners.ToArray())
        {
            listener(value, Options.DefaultName);
        }
    }
}
