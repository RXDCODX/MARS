using MARS.Discord.Application.Configuration;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Discord.Infrastructure.Services.TtsVoiceRelay;
using MARS.Discord.Tests.Services;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace MARS.Discord.Tests.Live;

/// <summary>
/// Живые проверки релея TTS против настоящего Discord.
/// </summary>
/// <remarks>
/// Тесты запускаются только когда заполнены ключи в корневом
/// <c>.env.development</c> и хост на Windows: нативы VoiceNext в NuGet есть
/// только под win-x64/win-x86. В CI (<c>ubuntu-latest</c>) ключей нет, поэтому
/// набор скипается целиком. Бот реально заходит в канал и проигрывает тон —
/// это слышно участникам канала.
///
/// Бот играет роль целевого пользователя: он сам заходит в канал, и
/// маршрутизация включается по факту его присутствия. Так проверяется реальный
/// путь подключения без второго бота.
/// </remarks>
[Trait("Category", "Live")]
public class DiscordTtsVoiceRelayLiveTests
{
    private const string TokenKey = "MARS_DISCORD_TTS_RELAY_TOKEN";
    private const string ChannelKey = "MARS_DISCORD_TTS_RELAY_VOICE_CHANNEL_ID";
    private const string GuildKey = "MARS_DISCORD_TTS_RELAY_GUILD_ID";
    private const string SharedTokenKey = "MARS_DISCORD_TTS_RELAY_ALLOW_SHARED_TOKEN";

    /// <summary>
    /// Бот подключается к голосовому каналу, маршрутизация включается по
    /// присутствию целевого пользователя, PCM реально уходит в voice.
    /// </summary>
    [Fact]
    public async Task BotJoinsChannelAndPlaysPcm()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (token, channelId) = ReadSettings();

        var gateway = CreateGateway(token);
        await gateway.StartAsync(cancellationToken);

        DiscordTtsVoiceRelayService? service = null;
        try
        {
            var client = await WaitForClientAsync(gateway, cancellationToken);
            await WaitForVoiceChannelAsync(client, channelId, cancellationToken);

            var configuration = new DiscordConfiguration
            {
                Token = token,
                TtsRelayTargetUserId = client.CurrentUser.Id,
                TtsRelayTargetVoiceChannelId = channelId,
            };
            service = CreateService(gateway, configuration);

            await service.StartAsync(cancellationToken);
            Assert.False(service.IsVoiceRoutingEnabled);

            var connection = await service
                .EnsureVoiceConnectionAsync(cancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            Assert.NotNull(connection);

            // Монитор перечитывает состояние раз в 5 секунд; голосовое
            // состояние бота появляется в кэше гильдии асинхронно.
            await WaitUntilAsync(
                () => service.IsVoiceRoutingEnabled,
                TimeSpan.FromSeconds(30),
                "Маршрутизация не включилась после входа бота в канал.",
                cancellationToken
            );

            // Возврат означает, что фраза записана в voice-канал и дождалась
            // окончания speaking. Отдельная проверка RTCP-задержки здесь
            // нестабильна: для полусекундного тона отчёт может не прийти.
            var pcm = TestAudio.SinePcm(48000, 2, 500);
            await service
                .PlayRelayedAudioCoreAsync(pcm, 48000, 2, "MARS live test", cancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);

            Assert.NotNull(service.VoiceConnection);
            Assert.False(service.VoiceConnection!.IsSpeaking);
        }
        finally
        {
            if (service is not null)
            {
                try
                {
                    await service
                        .StopAsync(cancellationToken)
                        .WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
                }
                catch (TimeoutException) { }
            }

            await gateway
                .StopAsync(cancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
        }
    }

    /// <summary>
    /// При выключенной маршрутизации аудио отбрасывается, и бот не входит в
    /// канал: TTS не должен зависеть от голосового канала.
    /// </summary>
    [Fact]
    public async Task AudioIsDroppedWhenRoutingIsOff()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (token, channelId) = ReadSettings();

        var gateway = CreateGateway(token);
        await gateway.StartAsync(cancellationToken);

        DiscordTtsVoiceRelayService? service = null;
        try
        {
            await WaitForClientAsync(gateway, cancellationToken);

            // Целевой пользователь заведомо не в канале.
            var configuration = new DiscordConfiguration
            {
                Token = token,
                TtsRelayTargetUserId = 1,
                TtsRelayTargetVoiceChannelId = channelId,
            };
            service = CreateService(gateway, configuration);

            await service.StartAsync(cancellationToken);
            Assert.False(service.IsVoiceRoutingEnabled);

            await service.HandleRelayedAudioAsync(
                TestAudio.SinePcm(48000, 2, 100),
                48000,
                2,
                "должно быть отброшено",
                cancellationToken
            );

            await Task.Delay(500, cancellationToken);

            Assert.Null(service.VoiceConnection);
            Assert.False(service.IsVoiceRoutingEnabled);
        }
        finally
        {
            if (service is not null)
            {
                await service.StopAsync(cancellationToken);
            }

            await gateway.StopAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Читает настройки живого прогона. Без Windows/токенов тест именно
    /// скипается (<see cref="Assert.Skip(string)"/>), а не проходит вхолостую.
    /// </summary>
    private static LiveSettings ReadSettings()
    {
        var token = string.Empty;
        ulong channelId = 0;

        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip(
                "Живые тесты голоса требуют Windows: нативы VoiceNext есть только под win-x64."
            );
        }

        var values = LiveTestEnvironment.Load();

        if (!LiveTestEnvironment.TryGet(values, TokenKey, out token))
        {
            Assert.Skip($"В .env.development не задан {TokenKey}.");
        }

        if (
            LiveTestEnvironment.TryGet(values, "DISCORD_BOT_TOKEN", out var productionToken)
            && token == productionToken
            && !SharedTokenIsAllowed(values)
        )
        {
            Assert.Skip(
                "MARS_DISCORD_TTS_RELAY_TOKEN совпадает с DISCORD_BOT_TOKEN: второй экземпляр того же бота "
                    + "ломает voice-сессию работающего бота (4006 Session is no longer valid). "
                    + "Используйте отдельный тестовый токен или явно разрешите общий токен "
                    + "MARS_DISCORD_TTS_RELAY_ALLOW_SHARED_TOKEN=true, остановив прод-бота."
            );
        }

        if (
            !LiveTestEnvironment.TryGet(values, ChannelKey, out var channelText)
            || !ulong.TryParse(channelText, out channelId)
            || channelId == 0
        )
        {
            Assert.Skip($"В .env.development не задан корректный {ChannelKey}.");
        }

        // GuildId не обязателен: канал ищется по всем гильдиям бота, но если
        // он задан — проверяем, что такой ключ вообще есть и корректен.
        if (
            LiveTestEnvironment.TryGet(values, GuildKey, out var guildText)
            && !ulong.TryParse(guildText, out _)
        )
        {
            Assert.Skip($"В .env.development некорректный {GuildKey}.");
        }

        return new LiveSettings(token, channelId);
    }

    private readonly record struct LiveSettings(string Token, ulong ChannelId);

    /// <summary>
    /// Общий токен с работающим ботом ломает его voice-сессию (4006). Разрешаем
    /// это только явно — например, когда прод-бот остановлен на время проверки.
    /// </summary>
    private static bool SharedTokenIsAllowed(Dictionary<string, string?> values) =>
        LiveTestEnvironment.TryGet(values, SharedTokenKey, out var raw)
        && (raw == "1" || bool.TryParse(raw, out var allowed) && allowed);

    private static DiscordGatewayService CreateGateway(string token) =>
        new(
            Options.Create(new DiscordConfiguration { Token = token }),
            NullLogger<DiscordGatewayService>.Instance
        );

    private static DiscordTtsVoiceRelayService CreateService(
        DiscordGatewayService gateway,
        DiscordConfiguration configuration
    ) =>
        new(
            gateway,
            new FakeTtsHubClient(),
            Options.Create(configuration),
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<DiscordTtsVoiceRelayService>.Instance
        );

    private static async Task<DSharpPlus.DiscordClient> WaitForClientAsync(
        DiscordGatewayService gateway,
        CancellationToken cancellationToken
    )
    {
        await WaitUntilAsync(
            () => gateway.Client is { CurrentUser: not null } client && client.Guilds.Count > 0,
            TimeSpan.FromSeconds(60),
            "Discord клиент не подключился: проверьте токен и доступ к gateway.",
            cancellationToken
        );

        return gateway.Client!;
    }

    private static async Task WaitForVoiceChannelAsync(
        DSharpPlus.DiscordClient client,
        ulong channelId,
        CancellationToken cancellationToken
    )
    {
        await WaitUntilAsync(
            () =>
                client.Guilds.Values.Any(guild =>
                    guild.Channels.TryGetValue(channelId, out var channel) && channel is not null
                ),
            TimeSpan.FromSeconds(60),
            $"Голосовой канал {channelId} не найден в кэше гильдий бота.",
            cancellationToken
        );
    }

    private static async Task WaitUntilAsync(
        Func<bool> condition,
        TimeSpan timeout,
        string failureMessage,
        CancellationToken cancellationToken
    )
    {
        var deadline = DateTime.UtcNow + timeout;

        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                Assert.Fail(failureMessage);
            }

            await Task.Delay(200, cancellationToken);
        }
    }
}
