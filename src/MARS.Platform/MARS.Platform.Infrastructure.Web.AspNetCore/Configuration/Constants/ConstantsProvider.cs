using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MARS.Shared.Constants.Platform;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;

/// <summary>
/// Держит действующие значения констант и обновляет конфигурацию без
/// перезапуска сервиса.
/// </summary>
/// <remarks>
/// <para>
/// Приоритет значения: runtime-переопределение &gt; значение окружения, уже
/// бывшее в конфигурации на старте &gt; значение из <c>.constants</c>. Значения
/// окружения запоминаются один раз до первой записи: иначе собственные же
/// значения констант выглядели бы как окружение. Дефолты из appsettings JSON
/// окружением не считаются и <c>.constants</c> не перекрывают.
/// </para>
/// <para>
/// Файл и переопределения перечитываются по таймеру. Ошибка чтения или
/// недоступность источника (<c>null</c>) оставляют последние известные
/// значения; успешный пустой набор переопределений очищает их. В журнал
/// попадают только имена ключей и файлов, никогда значения.
/// </para>
/// </remarks>
public sealed class ConstantsProvider
    : IHostedService,
        IConstantsProvider,
        IConstantsOverrideApplier,
        IDisposable
{
    private const string DeletedChangeKind = "deleted";

    private readonly IOptions<ConstantsOptions> _options;
    private readonly ConstantsConfigurationProvider _configurationProvider;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;
    private readonly IReadOnlyList<IConstantsOverrideSource> _overrideSources;
    private readonly ILogger<ConstantsProvider> _logger;
    private readonly object _gate = new();
    private readonly Dictionary<string, string> _environmentValues = new(
        StringComparer.OrdinalIgnoreCase
    );
    private readonly Dictionary<string, string> _overrideValues = new(StringComparer.Ordinal);

    private IReadOnlyList<KeyValuePair<string, string>> _fileValues = [];
    private IReadOnlyDictionary<string, string> _values = new Dictionary<string, string>(
        StringComparer.Ordinal
    );
    private int _overrideVersion;
    private CancellationTokenSource? _stopping;
    private Task? _refreshLoop;
    private bool _missingFileLogged;

    public ConstantsProvider(
        IOptions<ConstantsOptions> options,
        ConstantsConfigurationProvider configurationProvider,
        IConfiguration configuration,
        IHostEnvironment environment,
        IEnumerable<IConstantsOverrideSource> overrideSources,
        ILogger<ConstantsProvider> logger
    )
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(configurationProvider);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(overrideSources);
        ArgumentNullException.ThrowIfNull(logger);

        _options = options;
        _configurationProvider = configurationProvider;
        _configuration = configuration;
        _environment = environment;
        _overrideSources = overrideSources.ToArray();
        _logger = logger;
    }

    public IReadOnlyDictionary<string, string> Values
    {
        get
        {
            lock (_gate)
            {
                return _values;
            }
        }
    }

    public event Action? Changed;

    public string? Get(string key)
    {
        lock (_gate)
        {
            return _values.TryGetValue(key, out var value) ? value : null;
        }
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            CaptureEnvironmentValues();
        }

        await ReloadAsync(initial: true, cancellationToken);

        _stopping = new CancellationTokenSource();
        _refreshLoop = RefreshLoopAsync(_stopping.Token);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        var stopping = _stopping;

        if (stopping is null)
        {
            return;
        }

        stopping.Cancel();

        if (_refreshLoop is not null)
        {
            try
            {
                await _refreshLoop.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // Остановка хоста отменяет и таймер, и ожидание.
            }
        }

        stopping.Dispose();
        _stopping = null;
        _refreshLoop = null;
    }

    public void Apply(string key, string value, string changeKind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var deleted = string.Equals(changeKind, DeletedChangeKind, StringComparison.Ordinal);
        Action? changed;

        lock (_gate)
        {
            _overrideVersion++;

            if (deleted)
            {
                if (!_overrideValues.Remove(key))
                {
                    return;
                }
            }
            else
            {
                _overrideValues[key] = value;
            }

            changed = ApplyEffectiveValuesLocked();
        }

        _logger.LogInformation(
            "Переопределение константы {Key} применено ({ChangeKind}).",
            key,
            changeKind
        );
        changed?.Invoke();
    }

    public void Dispose()
    {
        _stopping?.Dispose();
        _stopping = null;
    }

    /// <summary>Один шаг обновления: файл и переопределения перечитываются заново.</summary>
    internal Task RefreshAsync(CancellationToken cancellationToken) =>
        ReloadAsync(initial: false, cancellationToken);

    private async Task RefreshLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_options.Value.RefreshSeconds));

        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                try
                {
                    await RefreshAsync(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    _logger.LogWarning(
                        "Не удалось обновить константы ({ExceptionType}); остаются прежние значения.",
                        exception.GetType().Name
                    );
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Штатная остановка хоста.
        }
    }

    private async Task ReloadAsync(bool initial, CancellationToken cancellationToken)
    {
        int overrideVersion;
        lock (_gate)
        {
            overrideVersion = _overrideVersion;
        }

        var fileValues = ReadFileValues();
        var overrideValues = await LoadOverrideValuesAsync(initial, cancellationToken);
        Action? changed;

        lock (_gate)
        {
            if (fileValues is not null)
            {
                _fileValues = fileValues;
            }

            // Снимок переопределений, начатый до Apply, не должен перетереть
            // более свежее применённое значение. null — источник недоступен,
            // последние известные переопределения сохраняются.
            if (overrideValues is not null && overrideVersion == _overrideVersion)
            {
                _overrideValues.Clear();

                foreach (var pair in overrideValues)
                {
                    _overrideValues[pair.Key] = pair.Value;
                }
            }

            changed = ApplyEffectiveValuesLocked();
        }

        changed?.Invoke();
    }

    private async Task<IReadOnlyDictionary<string, string>?> LoadOverrideValuesAsync(
        bool initial,
        CancellationToken cancellationToken
    )
    {
        if (_overrideSources.Count == 0)
        {
            return null;
        }

        var merged = new Dictionary<string, string>(StringComparer.Ordinal);
        var anySucceeded = false;

        foreach (var source in _overrideSources)
        {
            try
            {
                var values = initial
                    ? await source.LoadAsync(cancellationToken)
                    : await source.RefreshAsync(cancellationToken);

                if (values is null)
                {
                    continue;
                }

                foreach (var pair in values)
                {
                    merged[pair.Key] = pair.Value;
                }

                anySucceeded = true;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Таймаут источника — недоступность, а не отмена хоста.
                _logger.LogWarning(
                    "Не удалось прочитать runtime-переопределения констант (OperationCanceledException); остаются прежние значения."
                );
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Только тип исключения: его текст может содержать значение константы.
                _logger.LogWarning(
                    "Не удалось прочитать runtime-переопределения констант ({ExceptionType}); остаются прежние значения.",
                    exception.GetType().Name
                );
            }
        }

        return anySucceeded ? merged : null;
    }

    private IReadOnlyList<KeyValuePair<string, string>>? ReadFileValues()
    {
        var fileName = _options.Value.FileName;
        var path = FindConstantsFile(fileName);

        if (path is null)
        {
            if (!_missingFileLogged)
            {
                _missingFileLogged = true;
                _logger.LogWarning(
                    "Файл констант {FileName} не найден; используются окружение и runtime-переопределения.",
                    fileName
                );
            }

            return null;
        }

        try
        {
            var content = ConstantsFile.Read(path);

            foreach (var error in content.Errors)
            {
                _logger.LogWarning("Файл констант {FileName}: {Error}", fileName, error);
            }

            return content.Values;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(
                "Не удалось прочитать файл констант {FileName} ({ExceptionType}).",
                fileName,
                exception.GetType().Name
            );
            return null;
        }
    }

    private void CaptureEnvironmentValues()
    {
        var providers = (_configuration as IConfigurationRoot)
            ?.Providers.Where(provider =>
                provider is not JsonConfigurationProvider
                && provider is not ConstantsConfigurationProvider
            )
            .Reverse()
            .ToArray();

        foreach (var descriptor in ConstantsRegistry.All)
        {
            var value = providers is null
                ? _configuration[descriptor.ConfigurationPath]
                : FirstProviderValue(providers, descriptor.ConfigurationPath);

            if (value is not null)
            {
                _environmentValues[descriptor.ConfigurationPath] = value;
            }
        }
    }

    private static string? FirstProviderValue(
        IReadOnlyList<IConfigurationProvider> providers,
        string key
    )
    {
        foreach (var provider in providers)
        {
            if (provider.TryGet(key, out var value) && value is not null)
            {
                return value;
            }
        }

        return null;
    }

    private string? FindConstantsFile(string fileName) =>
        FindUpward(_environment.ContentRootPath, fileName)
        ?? FindUpward(AppContext.BaseDirectory, fileName);

    private static string? FindUpward(string startPath, string fileName)
    {
        if (string.IsNullOrWhiteSpace(startPath))
        {
            return null;
        }

        var directory = new DirectoryInfo(startPath);

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, fileName);

            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        return null;
    }

    /// <summary>
    /// Пересчитывает действующие значения и пишет их в конфигурацию. Вызывается
    /// только под <see cref="_gate"/>; возвращает подписчиков <see cref="Changed"/>,
    /// чтобы событие поднять уже без блокировки.
    /// </summary>
    private Action? ApplyEffectiveValuesLocked()
    {
        var effective = new Dictionary<string, string>(StringComparer.Ordinal);
        var mapped = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var pair in _fileValues)
        {
            effective[pair.Key] = EnvironmentOrFileValue(pair.Key, pair.Value);
        }

        foreach (var pair in _overrideValues)
        {
            effective[pair.Key] = pair.Value;
        }

        foreach (var descriptor in ConstantsRegistry.All)
        {
            if (effective.TryGetValue(descriptor.Key, out var value))
            {
                mapped[descriptor.ConfigurationPath] = value;
            }
            else if (
                _environmentValues.TryGetValue(descriptor.ConfigurationPath, out var environment)
            )
            {
                effective[descriptor.Key] = environment;
                mapped[descriptor.ConfigurationPath] = environment;
            }
        }

        _values = effective;
        _configurationProvider.Apply(mapped);

        if (_configuration is IConfigurationRoot root)
        {
            root.Reload();
        }

        return Changed;
    }

    private string EnvironmentOrFileValue(string key, string fileValue)
    {
        if (
            ConstantsRegistry.Find(key) is { } descriptor
            && _environmentValues.TryGetValue(descriptor.ConfigurationPath, out var environment)
        )
        {
            return environment;
        }

        return fileValue;
    }
}
