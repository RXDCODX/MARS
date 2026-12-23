using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;

/// <summary>
/// Источник runtime-переопределений констант (Admin по gRPC, своя база и т.п.).
/// </summary>
public interface IConstantsOverrideSource
{
    /// <summary>
    /// Читает действующие переопределения. <c>null</c> означает, что источник
    /// недоступен или не имеет мнения: последние известные переопределения
    /// сохраняются. Непустой или пустой словарь — авторитетное состояние,
    /// включая случай, когда переопределений нет.
    /// </summary>
    Task<IReadOnlyDictionary<string, string>?> LoadAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Читает действующие переопределения при периодическом обновлении.
    /// Семантика <c>null</c> та же, что у <see cref="LoadAsync" />.
    /// </summary>
    Task<IReadOnlyDictionary<string, string>?> RefreshAsync(CancellationToken cancellationToken);
}
