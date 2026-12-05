namespace MARS.Discord.Application.Models;

public class DiscordOperationResult(
    bool success = false,
    string? message = null,
    object? data = null
)
{
    public bool Success { get; set; } = success;
    public string? Message { get; set; } = message;
    public object? Data { get; set; } = data;

    public static DiscordOperationResult Ok(string? message = null, object? data = null) =>
        new(true, message, data);

    public static DiscordOperationResult Bad(string? message = null, object? data = null) =>
        new(false, message, data);

    public static bool operator !(DiscordOperationResult DiscordOperationResult) =>
        !DiscordOperationResult.Success;

    public static bool operator true(DiscordOperationResult DiscordOperationResult) =>
        DiscordOperationResult.Success == true;

    public static bool operator false(DiscordOperationResult DiscordOperationResult) =>
        DiscordOperationResult.Success == false;

    // Completes the conditional logical operators: "&&" first checks operator
    // false, then combines the right-hand result only when the left succeeded.
    // Preserve the first failure so its diagnostic message/data are not lost.
    public static DiscordOperationResult operator &(
        DiscordOperationResult left,
        DiscordOperationResult right
    ) => left.Success ? right : left;
}
