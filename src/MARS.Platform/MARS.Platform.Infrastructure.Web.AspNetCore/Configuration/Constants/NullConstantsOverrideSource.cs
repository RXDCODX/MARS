using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;

/// <summary>
/// Источник по умолчанию: переопределений нет, работают окружение и файл.
/// Возвращает авторитетный пустой набор, а не <c>null</c>.
/// </summary>
public sealed class NullConstantsOverrideSource : IConstantsOverrideSource
{
    private static readonly IReadOnlyDictionary<string, string> Empty = new Dictionary<
        string,
        string
    >(StringComparer.Ordinal);

    public Task<IReadOnlyDictionary<string, string>?> LoadAsync(
        CancellationToken cancellationToken
    ) => Task.FromResult<IReadOnlyDictionary<string, string>?>(Empty);

    public Task<IReadOnlyDictionary<string, string>?> RefreshAsync(
        CancellationToken cancellationToken
    ) => Task.FromResult<IReadOnlyDictionary<string, string>?>(Empty);
}
