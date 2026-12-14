using MARS.Discord.Api.Models;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.LinkRules;
using MARS.Shared.Kernel.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MARS.Discord.Api.Controllers;

/// <summary>
/// Данные для панели правил замены ссылок Discord: каталог переменных, каналы
/// гильдий и предпросмотр шаблона.
/// </summary>
[ApiController]
[Route("api/DiscordLinkRules")]
[Tags("DiscordLinkRules")]
public class DiscordLinkRulesController(
    IDiscordGatewayStatus gatewayService,
    ILogger<DiscordLinkRulesController> logger
) : ControllerBase
{
    [HttpGet("variables")]
    public ActionResult<
        DiscordOperationResult<IReadOnlyList<DiscordLinkRuleVariableDto>>
    > GetVariables()
    {
        try
        {
            var variables = DiscordLinkRuleVariables
                .Catalog.Select(variable => new DiscordLinkRuleVariableDto(
                    variable.Name,
                    variable.Description,
                    variable.Example
                ))
                .ToList();

            return Ok(
                DiscordOperationResult<IReadOnlyList<DiscordLinkRuleVariableDto>>.Ok(
                    "Variables retrieved",
                    variables
                )
            );
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Не удалось получить переменные правил замены ссылок Discord"
            );
            return Ok(
                DiscordOperationResult<IReadOnlyList<DiscordLinkRuleVariableDto>>.Bad(
                    "Не удалось получить переменные правил"
                )
            );
        }
    }

    [HttpGet("channels")]
    public async Task<
        ActionResult<DiscordOperationResult<IReadOnlyList<DiscordLinkRuleChatOptionDto>>>
    > GetChannels(CancellationToken cancellationToken = default)
    {
        try
        {
            var channels = await gatewayService.ListGuildTextChannelsAsync(cancellationToken) ?? [];
            var options = channels
                .Select(channel => new DiscordLinkRuleChatOptionDto(channel.Id, channel.Title))
                .ToList();

            return Ok(
                DiscordOperationResult<IReadOnlyList<DiscordLinkRuleChatOptionDto>>.Ok(
                    "Channels retrieved",
                    options
                )
            );
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Не удалось получить каналы гильдий Discord");
            return Ok(
                DiscordOperationResult<IReadOnlyList<DiscordLinkRuleChatOptionDto>>.Bad(
                    "Не удалось получить каналы гильдий"
                )
            );
        }
    }

    [HttpPost("preview")]
    public ActionResult<DiscordOperationResult<DiscordLinkRulePreviewDto>> Preview(
        [FromBody] DiscordLinkRulePreviewRequest request
    )
    {
        try
        {
            var validation = LinkRuleEngine.ValidatePattern(request.Pattern);
            if (validation is not null)
            {
                return Ok(DiscordOperationResult<DiscordLinkRulePreviewDto>.Bad(validation));
            }

            var rule = new LinkRuleDefinition(
                Guid.Empty,
                0,
                true,
                request.Pattern,
                request.Replacement ?? string.Empty,
                LinkRuleAction.Reply,
                LinkRulePlatform.Discord,
                LinkRuleChatScope.All,
                false,
                []
            );

            var matches = LinkRuleEngine.Evaluate(
                request.Text,
                [rule],
                LinkRulePlatform.Discord,
                new LinkRuleContext("0", false, DiscordLinkRuleVariables.CreatePreviewValues())
            );

            var links = new List<string>();
            foreach (var match in matches)
            {
                foreach (var link in match.Links)
                {
                    if (!links.Contains(link, StringComparer.Ordinal))
                    {
                        links.Add(link);
                    }
                }
            }

            return Ok(
                DiscordOperationResult<DiscordLinkRulePreviewDto>.Ok(
                    "Preview built",
                    new DiscordLinkRulePreviewDto(links, links.Count > 0)
                )
            );
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Не удалось построить предпросмотр правил замены ссылок");
            return Ok(
                DiscordOperationResult<DiscordLinkRulePreviewDto>.Bad(
                    "Не удалось построить предпросмотр"
                )
            );
        }
    }
}
