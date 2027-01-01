using System.Text;
using System.Text.Json;
using MARS.Shared.Constants.SoundRequest;
using MARS.Shared.Contracts.Models;
using MARS.Shared.Kernel;
using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Application.Ports;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Infrastructure.Services.YouTube;
using Microsoft.AspNetCore.Mvc;

namespace MARS.SoundRequest.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SoundRequestController(
    MainPlayer player,
    SoundRequestCommandsService service,
    SoundRequestUserQueue queue,
    YouTubeCatalogService youTubeCatalog,
    ILogger<SoundRequestController> logger,
    BrowserTrackStateService? browserTracks = null
) : ControllerBase
{
    private static readonly JsonSerializerOptions BrowserTrackJsonOptions = new(
        JsonSerializerDefaults.Web
    );

    /// <summary>
    /// Получить состояние плеера
    /// </summary>
    [HttpGet("state")]
    public ActionResult<OperationResult<PlayerState>> GetPlayerState()
    {
        ActionResult<OperationResult<PlayerState>> result;

        try
        {
            var state = player.GetState();
            if (browserTracks is not null)
            {
                state.BrowserTrack = browserTracks.GetVisible(state);
            }

            result = Ok(OperationResult<PlayerState>.Ok(state));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при получении состояния плеера");
            result = Ok(OperationResult<PlayerState>.Fail("Ошибка при получении состояния плеера"));
        }

        return result;
    }

    /// <summary>
    /// Получить очередь элементов
    /// </summary>
    [HttpGet("queue")]
    public async Task<ActionResult<OperationResult<List<QueueItem>>>> GetQueue(
        CancellationToken ct = default
    )
    {
        ActionResult<OperationResult<List<QueueItem>>> result;

        try
        {
            var queueItems = await player.GetQueueAsync();
            result = Ok(OperationResult<List<QueueItem>>.Ok(queueItems));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при получении очереди");
            result = Ok(OperationResult<List<QueueItem>>.Fail("Ошибка при получении очереди"));
        }

        return result;
    }

    /// <summary>
    /// Получить историю воспроизведенных треков
    /// </summary>
    [HttpGet("history")]
    public async Task<ActionResult<OperationResult<List<BaseTrackInfo>>>> GetHistory(
        [FromQuery] int count = 20,
        CancellationToken ct = default
    )
    {
        ActionResult<OperationResult<List<BaseTrackInfo>>> result;

        try
        {
            var history = await player.GetHistoryAsync(count);
            result = Ok(OperationResult<List<BaseTrackInfo>>.Ok(history));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при получении истории");
            result = Ok(OperationResult<List<BaseTrackInfo>>.Fail("Ошибка при получении истории"));
        }

        return result;
    }

    /// <summary>
    /// Получить историю воспроизведенных треков как элементы очереди
    /// </summary>
    [HttpGet("history/queue-items")]
    public async Task<ActionResult<OperationResult<List<QueueItem>>>> GetHistoryQueueItems(
        [FromQuery] int count = 20,
        CancellationToken ct = default
    )
    {
        ActionResult<OperationResult<List<QueueItem>>> result;

        try
        {
            var historyItems = await player.GetHistoryQueueItemsAsync(count);
            result = Ok(OperationResult<List<QueueItem>>.Ok(historyItems));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при получении истории как QueueItem");
            result = Ok(OperationResult<List<QueueItem>>.Fail("Ошибка при получении истории"));
        }

        return result;
    }

    /// <summary>
    /// Получить текущую или последнюю проигранную песню
    /// </summary>
    [HttpGet("current-song")]
    public async Task<ActionResult<OperationResult<string>>> GetCurrentSong(
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<OperationResult<string>> result;

        try
        {
            var message = await service.GetCurrentSongAsync(cancellationToken);
            result = Ok(OperationResult<string>.Ok(message));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при получении текущей песни");
            result = Ok(OperationResult<string>.Fail("Ошибка при получении текущей песни"));
        }

        return result;
    }

    /// <summary>
    /// Удалить элемент из очереди
    /// </summary>
    [HttpDelete("queue/{queueItemId}")]
    public async Task<ActionResult<OperationResult>> DeleteFromQueue(
        [FromRoute] Guid queueItemId,
        CancellationToken ct = default
    )
    {
        ActionResult<OperationResult> result;

        try
        {
            if (queueItemId != Guid.Empty)
            {
                var queueItem = await queue.GetQueueItemByIdAsync(queueItemId);

                if (queueItem != null)
                {
                    await queue.RemoveFromQueueAsync(queueItemId);
                    result = Ok(OperationResult.Ok());
                }
                else
                {
                    result = Ok(OperationResult.Fail("Элемент не найден в очереди"));
                }
            }
            else
            {
                result = Ok(OperationResult.Fail("Некорректный идентификатор элемента"));
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при удалении элемента из очереди: Id={Id}", queueItemId);
            result = Ok(OperationResult.Fail("Ошибка при удалении элемента из очереди"));
        }

        return result;
    }

    /// <summary>
    /// Добавить трек в очередь
    /// </summary>
    [HttpPost("add-track")]
    public async Task<ActionResult<OperationResult<string>>> AddTrack(
        [FromQuery] string query,
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<OperationResult<string>> result;

        try
        {
            if (!string.IsNullOrWhiteSpace(query))
            {
                var processedQuery = query.Trim();
                if (processedQuery.StartsWith("!sr", StringComparison.OrdinalIgnoreCase))
                {
                    processedQuery = processedQuery.Substring(3).TrimStart();
                }

                var message = await service.AddTrackAsync(
                    processedQuery,
                    "web-user",
                    cancellationToken,
                    "Веб-панель"
                );

                result = Ok(OperationResult<string>.Ok(message));
            }
            else
            {
                result = Ok(
                    OperationResult<string>.Fail("Необходимо указать URL или название трека")
                );
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при добавлении трека в очередь: Query={Query}", query);
            result = Ok(OperationResult<string>.Fail("Ошибка при добавлении трека в очередь"));
        }

        return result;
    }

    /// <summary>
    /// Поиск видео YouTube для формы SoundRequest.
    /// </summary>
    [HttpGet("search")]
    public async Task<ActionResult<OperationResult<List<YouTubeSearchResultDto>>>> Search(
        [FromQuery] string query,
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<OperationResult<List<YouTubeSearchResultDto>>> result;

        if (string.IsNullOrWhiteSpace(query))
        {
            result = Ok(
                OperationResult<List<YouTubeSearchResultDto>>.Fail(
                    "Необходимо указать поисковый запрос"
                )
            );
        }
        else
        {
            try
            {
                var tracks = await youTubeCatalog.SearchAsync(query, limit, cancellationToken);
                result = Ok(OperationResult<List<YouTubeSearchResultDto>>.Ok([.. tracks]));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка поиска YouTube: Query={Query}", query);
                result = Ok(
                    OperationResult<List<YouTubeSearchResultDto>>.Fail("Ошибка при поиске треков")
                );
            }
        }

        return result;
    }

    /// <summary>
    /// Состояние RAM-кеша YouTube. Неизвестное видео — статус <c>none</c>, а не 404.
    /// </summary>
    [HttpGet("cache/{videoId}")]
    public async Task<ActionResult<OperationResult<YouTubeCacheStatusDto>>> GetCacheStatus(
        [FromRoute] string videoId,
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<OperationResult<YouTubeCacheStatusDto>> result;

        try
        {
            var status = await youTubeCatalog.GetCacheStatusAsync(videoId, cancellationToken);
            result = Ok(OperationResult<YouTubeCacheStatusDto>.Ok(status));
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Ошибка получения статуса кеша YouTube: VideoId={VideoId}",
                videoId
            );
            result = Ok(
                OperationResult<YouTubeCacheStatusDto>.Fail("Ошибка при получении статуса кеша")
            );
        }

        return result;
    }

    /// <summary>
    /// Немедленно воспроизвести трек из очереди
    /// </summary>
    [HttpPost("play-now/{queueItemId}")]
    public async Task<ActionResult<OperationResult<string>>> PlayQueueItemNow(
        [FromRoute] Guid queueItemId,
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<OperationResult<string>> result;

        try
        {
            if (queueItemId != Guid.Empty)
            {
                var message = await service.PlayQueueItemNowAsync(queueItemId, cancellationToken);
                result = Ok(OperationResult<string>.Ok(message));
            }
            else
            {
                result = Ok(OperationResult<string>.Fail("Некорректный идентификатор элемента"));
            }
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Ошибка при немедленном воспроизведении трека: QueueItemId={QueueItemId}",
                queueItemId
            );
            result = Ok(OperationResult<string>.Fail("Ошибка при воспроизведении трека"));
        }

        return result;
    }

    /// <summary>
    /// Принять эфемерный отчёт userscript'а о треке, играющем в браузере.
    /// </summary>
    [HttpPost("userscript/browser-track")]
    public async Task<ActionResult<OperationResult>> ReportBrowserTrack(
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<OperationResult> result;

        try
        {
            if (
                Request.ContentType is not { } contentType
                || !contentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase)
            )
            {
                result = Ok(OperationResult.Fail("Ожидается Content-Type: application/json"));
            }
            else if (await ReadBrowserTrackBodyAsync(cancellationToken) is not { } body)
            {
                result = Ok(OperationResult.Fail("Слишком большой запрос"));
            }
            else if (body.Length == 0)
            {
                result = Ok(OperationResult.Fail("Пустое тело запроса"));
            }
            else if (!TryParseBrowserTrackRequest(body, out var request))
            {
                result = Ok(OperationResult.Fail("Некорректный JSON"));
            }
            else if (
                !BrowserTrackReportValidator.TryValidate(
                    request,
                    out var report,
                    out var validationError
                )
            )
            {
                result = Ok(OperationResult.Fail(validationError));
            }
            else if (browserTracks is null)
            {
                result = Ok(OperationResult.Fail("Сервис приёма трека браузера недоступен"));
            }
            else
            {
                await browserTracks.ApplyAsync(report!);
                result = Ok(OperationResult.Ok());
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при обработке отчёта трека браузера");
            result = Ok(OperationResult.Fail("Ошибка при обработке отчёта трека браузера"));
        }

        return result;
    }

    private async Task<string?> ReadBrowserTrackBodyAsync(CancellationToken cancellationToken)
    {
        const int maxBytes = BrowserTrackConstants.MaxRequestBytes;
        if (Request.ContentLength > maxBytes)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[1024];

        while (true)
        {
            var read = await Request.Body.ReadAsync(chunk, cancellationToken);
            if (read == 0)
            {
                break;
            }

            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static bool TryParseBrowserTrackRequest(
        string body,
        out BrowserTrackReportRequest? request
    )
    {
        try
        {
            request = JsonSerializer.Deserialize<BrowserTrackReportRequest>(
                body,
                BrowserTrackJsonOptions
            );
            return true;
        }
        catch (JsonException)
        {
            request = null;
            return false;
        }
    }

    public class QueueReorderRequest
    {
        public Guid QueueItemId { get; set; }
        public int NewPosition { get; set; }
    }

    /// <summary>
    /// Поменять позицию элемента в очереди
    /// </summary>
    [HttpPost("queue/reorder")]
    public async Task<ActionResult<OperationResult<string>>> ReorderQueueItem(
        [FromBody] QueueReorderRequest? request,
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<OperationResult<string>> result;

        try
        {
            if (request == null || request.QueueItemId == Guid.Empty)
            {
                result = Ok(OperationResult<string>.Fail("Некорректный запрос"));
            }
            else
            {
                var message = await service.ReorderQueueItemAsync(
                    request.QueueItemId,
                    request.NewPosition,
                    cancellationToken
                );

                result = Ok(OperationResult<string>.Ok(message));
            }
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Ошибка при перестановке элемента очереди: Id={Id}",
                request?.QueueItemId
            );
            result = Ok(OperationResult<string>.Fail("Ошибка при перестановке элемента очереди"));
        }

        return result;
    }
}
