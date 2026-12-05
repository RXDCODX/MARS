namespace MARS.Admin.Api.Contracts;

public class AdminOperationResult(bool success = false, string? message = null, object? data = null)
{
    public bool Success { get; set; } = success;
    public string? Message { get; set; } = message;
    public object? Data { get; set; } = data;

    public static AdminOperationResult Ok(string? message = null, object? data = null) =>
        new(true, message, data);

    public static AdminOperationResult Bad(string? message = null, object? data = null) =>
        new(false, message, data);

    public static AdminOperationResult Some(
        bool success = false,
        string? message = null,
        object? data = null
    ) => new(success, message, data);

    public static bool operator !(AdminOperationResult AdminOperationResult) =>
        !AdminOperationResult.Success;

    public static bool operator true(AdminOperationResult AdminOperationResult) =>
        AdminOperationResult.Success == true;

    public static bool operator false(AdminOperationResult AdminOperationResult) =>
        AdminOperationResult.Success == false;

    // Completes the conditional logical operators: "&&" first checks operator
    // false, then combines the right-hand result only when the left succeeded.
    // Preserve the first failure so its diagnostic message/data are not lost.
    public static AdminOperationResult operator &(
        AdminOperationResult left,
        AdminOperationResult right
    ) => left.Success ? right : left;
}
