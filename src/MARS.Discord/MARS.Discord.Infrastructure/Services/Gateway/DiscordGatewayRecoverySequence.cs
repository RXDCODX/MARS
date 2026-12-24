namespace MARS.Discord.Infrastructure.Services.Gateway;

/// <summary>
/// Порядок восстановления gateway: сначала штатный ReconnectAsync с
/// подтверждением, и только при его неудаче — освобождение старого клиента и
/// пересоздание. Вынесен отдельно, чтобы порядок проверялся без сети.
/// </summary>
internal sealed class DiscordGatewayRecoverySequence(ILogger logger)
{
    public async Task<bool> RecoverAsync(
        bool hasExistingClient,
        bool forceRebuild,
        Func<CancellationToken, Task<bool>> trySoftReconnect,
        Func<Task> disposeExisting,
        Func<CancellationToken, Task<bool>> rebuildAndConnect,
        CancellationToken cancellationToken
    )
    {
        if (hasExistingClient && !forceRebuild)
        {
            if (await trySoftReconnect(cancellationToken))
            {
                return true;
            }

            logger.LogWarning(
                "Discord gateway: штатный ReconnectAsync не подтвердил восстановление за отведённое время, пересоздаю клиент"
            );
            await disposeExisting();
        }
        else if (hasExistingClient)
        {
            await disposeExisting();
        }

        return await rebuildAndConnect(cancellationToken);
    }
}
