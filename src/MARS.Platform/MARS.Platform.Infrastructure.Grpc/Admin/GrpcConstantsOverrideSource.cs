using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using Microsoft.Extensions.Options;

namespace MARS.Platform.Infrastructure.Grpc.Admin;

/// <summary>
/// Переопределения констант из Admin по gRPC. Без настроенного эндпоинта Admin
/// или в самом Admin источник возвращает <c>null</c> (недоступен): последние
/// известные значения сохраняются, файл и окружение остаются рабочими.
/// </summary>
public sealed class GrpcConstantsOverrideSource(
    IMarsGrpcClient grpcClient,
    IOptions<GrpcOptions> grpcOptions,
    IServiceIdentity serviceIdentity
) : IConstantsOverrideSource
{
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);

    public Task<IReadOnlyDictionary<string, string>?> LoadAsync(
        CancellationToken cancellationToken
    ) => ReadAsync(cancellationToken);

    public Task<IReadOnlyDictionary<string, string>?> RefreshAsync(
        CancellationToken cancellationToken
    ) => ReadAsync(cancellationToken);

    private async Task<IReadOnlyDictionary<string, string>?> ReadAsync(
        CancellationToken cancellationToken
    )
    {
        if (serviceIdentity.IsSelf("Admin") || !grpcOptions.Value.Endpoints.ContainsKey("Admin"))
        {
            return null;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(RequestTimeout);

        try
        {
            return await grpcClient
                .AdminConstants.GetOverridesAsync(timeout.Token)
                .WaitAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }
}
