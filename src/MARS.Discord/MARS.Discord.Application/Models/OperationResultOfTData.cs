namespace MARS.Discord.Application.Models;

public class DiscordOperationResult<TData>(
    bool success = false,
    string? message = null,
    TData data = default!
) : DiscordOperationResult(success, message)
{
    public new TData Data { get; set; } = data;

    public static DiscordOperationResult<TData> Ok(string? message = null, TData data = default!) =>
        new(true, message, data);

    public static DiscordOperationResult<TData> Bad(
        string? message = null,
        TData data = default!
    ) => new(false, message, data);

    public static implicit operator TData(DiscordOperationResult<TData> DiscordOperationResult) =>
        DiscordOperationResult.Data;
}
