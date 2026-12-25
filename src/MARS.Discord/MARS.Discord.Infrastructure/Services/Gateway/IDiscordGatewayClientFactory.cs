namespace MARS.Discord.Infrastructure.Services.Gateway;

internal interface IDiscordGatewayClientFactory
{
    IDiscordGatewayClient Create();
}
