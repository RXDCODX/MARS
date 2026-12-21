using MARS.Shared.Constants.Telegram;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Text;
using MARS.Telegram.Application.LinkRules;
using MARS.Telegram.Application.Models;
using MARS.Telegram.Application.Services;
using Microsoft.AspNetCore.Mvc;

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
    ITelegramChatCatalog chatCatalog,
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
            var chats = await chatCatalog.GetChatsAsync(cancellationToken);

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

        var context = new LinkRuleContext(
            variables[LinkRuleVariablesConstants.ChatId]!,
            false,
            variables
        );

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
