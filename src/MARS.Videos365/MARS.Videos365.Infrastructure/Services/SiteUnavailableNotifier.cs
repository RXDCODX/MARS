using System.Net;
using Grpc.Core;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Telegram;
using MARS.Shared.Contracts.TelegramAdmin;
using MARS.Shared.Kernel;
using Microsoft.Extensions.Logging;

namespace MARS.Videos365.Infrastructure.Services;

/// <summary>
/// Уведомляет администраторов о недоступности сайта-источника.
/// </summary>
/// <remarks>
/// Отправка идёт через <c>MARS.Telegram</c> по gRPC: свой клиент Telegram в
/// этом сервисе означал бы двух владельцев одного токена.
/// Уведомитель работает и без настроенного gRPC-клиента: в этом случае
/// уведомление не уходит, но конвейер продолжает работать.
/// </remarks>
public sealed class SiteUnavailableNotifier
{
    private readonly ITelegramAdminApi? _telegramApi;
    private readonly ILogger<SiteUnavailableNotifier> _logger;

    public SiteUnavailableNotifier(
        ITelegramAdminApi? telegramApi,
        ILogger<SiteUnavailableNotifier> logger
    )
    {
        _telegramApi = telegramApi;
        _logger = logger;
    }

    public SiteUnavailableNotifier(
        IMarsGrpcClient grpcClient,
        ILogger<SiteUnavailableNotifier> logger
    )
        : this(grpcClient?.Telegram?.Admin, logger)
    {
    }

    /// <summary>
    /// Отправляет сообщение администраторам. Ошибка отправки попадает в результат.
    /// </summary>
    public async Task<OperationResult<int>> NotifyAsync(
        Uri site,
        Exception error,
        CancellationToken cancellationToken
    )
    {
        if (_telegramApi is null)
        {
            _logger.LogWarning(
                "Telegram messenger is not configured: notification about {Site} was skipped",
                site
            );
            return OperationResult<int>.Fail("Telegram-клиент не настроен");
        }

        if (site is null || error is null)
        {
            return OperationResult<int>.Fail("Не заданы сайт или ошибка");
        }

        var message = $"""
            <b>Сайт {site} недоступен!</b>

            Ошибка: {error.Message}
            """;

        try
        {
            var reply = await _telegramApi.SendToAdminsAsync(
                new AdminMessageRequest
                {
                    Service = "MARS.Videos365",
                    Message = message,
                },
                cancellationToken
            );

            if (reply.Recipients > 0)
            {
                return OperationResult<int>.Ok(reply.Recipients);
            }

            return OperationResult<int>.Fail(
                "Не удалось отправить уведомление ни одному администратору"
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "Telegram notification failed");
            return OperationResult<int>.Fail(
                "Не удалось отправить уведомление ни одному администратору"
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Telegram notification to admins failed");
            return OperationResult<int>.Fail(
                "Не удалось отправить уведомление ни одному администратору"
            );
        }
    }
}