using System.Globalization;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Text;
using MARS.Telegram.Application.LinkRules;
using MARS.Telegram.Application.Models;
using MARS.Telegram.Domain.Entities;
using MARS.Telegram.Infrastructure.Postgres.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MARS.Telegram.Api.Rest.Controllers;

/// <summary>
/// Панель правил замены ссылок Telegram: каталог переменных, доступные чаты и
/// предпросмотр правила до сохранения.
/// </summary>
/// <remarks>
/// Контроллер называется TelegramLinkRules, и Swagger группирует его операции
/// под одноимённым тегом: панель собирает модуль по тегу, а не по сервису.
/// </remarks>
[ApiController]
[Route("api/TelegramLinkRules")]
public class TelegramLinkRulesController(
    IDbContextFactory<ChatDbContext> dbContextFactory,
    ILogger<TelegramLinkRulesController> logger
) : ControllerBase
{
    /// <summary>Переменные, которые правило может подставить в замену.</summary>
    [HttpGet("variables")]
    public ActionResult<OperationResult<IReadOnlyList<TelegramLinkRuleVariableDto>>> GetVariables()
    {
        var variables = LinkRuleVariables
            .All.Select(variable => new TelegramLinkRuleVariableDto(
                variable.Name,
                variable.Description,
                variable.Example
            ))
            .ToList();

        return Ok(OperationResult<IReadOnlyList<TelegramLinkRuleVariableDto>>.Ok(variables));
    }

    /// <summary>Зарегистрированные каналы и чаты бота для привязки правила.</summary>
    [HttpGet("chats")]
    public async Task<
        ActionResult<OperationResult<IReadOnlyList<TelegramLinkRuleChatOptionDto>>>
    > GetChats(CancellationToken cancellationToken = default)
    {
        try
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            var peers = await db
                .TelegramPeers.AsNoTracking()
                .Where(peer => peer.PeerKind != (int)TelegramPeerKind.User)
                .OrderBy(peer => peer.Title)
                .Select(peer => new { peer.Id, peer.Title })
                .ToListAsync(cancellationToken);

            var chats = peers
                .Select(peer =>
                {
                    var id = peer.Id.ToString(CultureInfo.InvariantCulture);
                    return new TelegramLinkRuleChatOptionDto(
                        id,
                        string.IsNullOrWhiteSpace(peer.Title) ? id : peer.Title
                    );
                })
                .ToList();

            return Ok(OperationResult<IReadOnlyList<TelegramLinkRuleChatOptionDto>>.Ok(chats));
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Не удалось прочитать чаты для правил замены ссылок");
            return StatusCode(
                500,
                OperationResult<IReadOnlyList<TelegramLinkRuleChatOptionDto>>.Fail(
                    "Не удалось прочитать список чатов"
                )
            );
        }
    }

    /// <summary>
    /// Прогоняет правило по образцу текста с примерными значениями переменных,
    /// чтобы автор увидел итоговые ссылки до сохранения.
    /// </summary>
    [HttpPost("preview")]
    public ActionResult<OperationResult<TelegramLinkRulePreviewDto>> Preview(
        [FromBody] TelegramLinkRulePreviewRequest? request
    )
    {
        if (request is null)
        {
            return Ok(OperationResult<TelegramLinkRulePreviewDto>.Fail("Тело запроса не передано"));
        }

        var patternError = LinkRuleEngine.ValidatePattern(request.Pattern);
        if (patternError is not null)
        {
            return Ok(OperationResult<TelegramLinkRulePreviewDto>.Fail(patternError));
        }

        var variables = LinkRuleVariables.All.ToDictionary(
            variable => variable.Name,
            variable => (string?)variable.Example,
            StringComparer.Ordinal
        );

        var rule = new LinkRuleDefinition(
            Guid.NewGuid(),
            0,
            true,
            request.Pattern!,
            request.Replacement ?? string.Empty,
            LinkRuleAction.Reply,
            LinkRulePlatform.Telegram,
            LinkRuleChatScope.All,
            false,
            []
        );

        var context = new LinkRuleContext(variables[LinkRuleVariables.ChatId]!, false, variables);

        var links = LinkRuleEngine
            .Evaluate(request.Text, [rule], LinkRulePlatform.Telegram, context)
            .SelectMany(match => match.Links)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return Ok(
            OperationResult<TelegramLinkRulePreviewDto>.Ok(
                new TelegramLinkRulePreviewDto(links, links.Count > 0)
            )
        );
    }
}
