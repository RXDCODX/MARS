using System.Diagnostics.CodeAnalysis;
using Grpc.Net.ClientFactory;
using MARS.Platform.Infrastructure.Grpc.Admin;
using MARS.Platform.Infrastructure.Grpc.Alerts;
using MARS.Platform.Infrastructure.Grpc.Commands;
using MARS.Platform.Infrastructure.Grpc.CommandsCatalog;
using MARS.Platform.Infrastructure.Grpc.Discord;
using MARS.Platform.Infrastructure.Grpc.MediaStorage;
using MARS.Platform.Infrastructure.Grpc.Settings;
using MARS.Platform.Infrastructure.Grpc.Shikimori;
using MARS.Platform.Infrastructure.Grpc.SoundRequest;
using MARS.Platform.Infrastructure.Grpc.Steam;
using MARS.Platform.Infrastructure.Grpc.Telegram;
using MARS.Platform.Infrastructure.Grpc.Tts;
using MARS.Platform.Infrastructure.Grpc.Twitch;
using MARS.Platform.Infrastructure.Grpc.WaifuGacha;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;

namespace MARS.Platform.Infrastructure.Grpc;

[ExcludeFromCodeCoverage]
public sealed class MarsGrpcClient(
    GrpcClientFactory clientFactory,
    IServiceIdentity serviceIdentity
) : IMarsGrpcClient
{
    private readonly Lazy<IWaifuGachaApi> _waifuGacha = new(() => new WaifuGachaApi(clientFactory));
    private readonly Lazy<IAlertsApi> _alerts = new(() => new AlertsApi(clientFactory));
    private readonly Lazy<ICommandsApi> _commands = new(() => new CommandsApi(clientFactory));
    private readonly Lazy<ICommandsCatalogApi> _commandsCatalog = new(() =>
        new CommandsCatalogApi(clientFactory)
    );
    private readonly Lazy<IMediaStorageApi> _mediaStorage = new(() =>
        new MediaStorageApi(clientFactory)
    );
    private readonly Lazy<IShikimoriApi> _shikimori = new(() => new ShikimoriApi(clientFactory));
    private readonly Lazy<IDiscordApi> _discord = new(() => new DiscordApi(clientFactory));
    private readonly Lazy<ITelegramApi> _telegram = new(() => new TelegramApi(clientFactory));
    private readonly Lazy<ITwitchApi> _twitch = new(() => new TwitchApi(clientFactory));
    private readonly Lazy<ISoundRequestApi> _soundRequest = new(() =>
        new SoundRequestApi(clientFactory)
    );
    private readonly Lazy<ITtsApi> _tts = new(() => new TtsApi(clientFactory));
    private readonly Lazy<ILinkRulesApi> _settings = new(() => new LinkRulesApi(clientFactory));
    private readonly Lazy<ISteamAuthApi> _steamAuth = new(() => new SteamAuthApi(clientFactory));
    private readonly Lazy<IAdminConstantOverrideApi> _adminConstants = new(() =>
        new AdminConstantOverrideApi(clientFactory)
    );

    public IWaifuGachaApi WaifuGacha
    {
        get
        {
            ThrowIfSelf("WaifuGacha");
            return _waifuGacha.Value;
        }
    }

    public IAlertsApi Alerts
    {
        get
        {
            ThrowIfSelf("Alerts");
            return _alerts.Value;
        }
    }

    public ICommandsApi Commands
    {
        get
        {
            ThrowIfSelf("Commands");
            return _commands.Value;
        }
    }

    public ICommandsCatalogApi CommandsCatalog
    {
        get { return _commandsCatalog.Value; }
    }

    public IMediaStorageApi MediaStorage
    {
        get
        {
            ThrowIfSelf("MediaStorage");
            return _mediaStorage.Value;
        }
    }

    public IShikimoriApi Shikimori
    {
        get
        {
            ThrowIfSelf("Shikimori");
            return _shikimori.Value;
        }
    }

    public IDiscordApi Discord
    {
        get
        {
            ThrowIfSelf("Discord");
            return _discord.Value;
        }
    }

    public ITelegramApi Telegram
    {
        get
        {
            ThrowIfSelf("Telegram");
            return _telegram.Value;
        }
    }

    public ITwitchApi Twitch
    {
        get
        {
            ThrowIfSelf("TwitchCore");
            return _twitch.Value;
        }
    }

    public ISoundRequestApi SoundRequest
    {
        get
        {
            ThrowIfSelf("SoundRequest");
            return _soundRequest.Value;
        }
    }

    public ITtsApi Tts
    {
        get
        {
            ThrowIfSelf("Tts");
            return _tts.Value;
        }
    }

    public ILinkRulesApi Settings
    {
        get
        {
            ThrowIfSelf("Settings");
            return _settings.Value;
        }
    }

    public ISteamAuthApi SteamAuth
    {
        get
        {
            ThrowIfSelf("Steam");
            return _steamAuth.Value;
        }
    }

    public IAdminConstantOverrideApi AdminConstants
    {
        get
        {
            ThrowIfSelf("Admin");
            return _adminConstants.Value;
        }
    }

    private void ThrowIfSelf(string serviceKey)
    {
        if (serviceIdentity.IsSelf(serviceKey))
        {
            throw new InvalidOperationException(
                $"Service '{serviceIdentity.LogicalName}' cannot call gRPC service '{serviceKey}' (self-call)."
            );
        }
    }
}
