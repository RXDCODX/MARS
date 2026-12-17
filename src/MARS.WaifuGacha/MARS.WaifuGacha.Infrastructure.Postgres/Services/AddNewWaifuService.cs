using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Http;
using MARS.Shared.Contracts.Models;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Observability;
using MARS.WaifuGacha.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MARS.WaifuGacha.Infrastructure.Postgres.Services;

public class AddNewWaifuService(
    IMarsGrpcClient grpcClient,
    WaifuRollService waifuRollService,
    WaifuRollEnsurenceService waifuDbHelper,
    WaifuRollGuaranteeService guaranteeService,
    IBusinessActivityLogger businessActivity
)
{
    private readonly IMarsGrpcClient _grpcClient = grpcClient;

    private const int GuaranteeRolls = 200;

    private static readonly System.Text.RegularExpressions.Regex CharacterIdRegex = new(
        @"characters/([a-zA-Z]*\d+)",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
            | System.Text.RegularExpressions.RegexOptions.Compiled
            | System.Text.RegularExpressions.RegexOptions.CultureInvariant
    );

    public async Task<OperationResult<AddNewWaifuResult>> AddNewWaifuAsync(
        string userInput,
        string userId,
        string displayName,
        bool isVip
    )
    {
        var id = GetShikimoriCharacterIdFromLink(userInput);

        if (id == 0)
        {
            return OperationResult<AddNewWaifuResult>.Fail(
                "Не удалось добавить супруга, кривая ссылка! :-("
            );
        }

        var character = await _grpcClient.Shikimori.GetCharacterAsync(id);

        if (character is null)
        {
            return OperationResult<AddNewWaifuResult>.Fail(
                "Не удалось добавить супруга, проблема с ссылкой и получением с неё id персонажа! :-("
            );
        }

        var waifuResult = await waifuRollService.AddNewWaifu(character);

        if (!waifuResult.Success || waifuResult.Result?.Waifu is null)
        {
            return OperationResult<AddNewWaifuResult>.Fail(
                waifuResult.ErrorMessage ?? "Не удалось добавить супруга! :-("
            );
        }

        var waifu = waifuResult.Result.Waifu;
        waifu.IsAdded = true;

        waifu = await waifuDbHelper.EnsureMangaAndAnimeTitleExists(waifu);

        var result = new AddNewWaifuResult { Waifu = waifu, DisplayName = displayName };

        if (!isVip)
        {
            await guaranteeService.IncrementRollCountAsync(userId);
            var vipDropped = await guaranteeService.CheckVipDropAsync(userId);

            if (vipDropped.Result?.IsVipDropped == true)
            {
                result.VipDropped = true;
            }
            else
            {
                var guaranteeInfo = await guaranteeService.GetGuaranteeInfoAsync(userId);
                result.RollsUntilGuarantee =
                    GuaranteeRolls - (guaranteeInfo.Result?.RollCount ?? 0);
            }
        }

        businessActivity.Log(
            new BusinessActivity
            {
                Category = "waifu",
                Action = "spouse-added",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "user",
                ActorId = userId,
                ActorDisplayName = displayName,
                Platform = "Twitch",
                SubjectType = "waifu",
                SubjectId = waifu.ShikiId,
                Summary = $"добавил супруга \"{waifu.Name}\"",
                Metadata = new Dictionary<string, string?>
                {
                    ["vipDropped"] = result.VipDropped.ToString(),
                },
            }
        );

        return OperationResult<AddNewWaifuResult>.Ok(result);
    }

    /// <summary>
    /// Id персонажа из ссылки вида <c>https://shikimori.one/characters/1-naruto</c>.
    /// Хост больше не сверяется с настройкой сервиса: зритель может прислать
    /// зеркало сайта, а персонаж у Shikimori один.
    /// </summary>
    private long GetShikimoriCharacterIdFromLink(string url)
    {
        var match = CharacterIdRegex.Match(url);

        if (!match.Success)
        {
            return 0;
        }

        var characterId = match.Groups[1].Value;
        return long.Parse(characterId);
    }
}
