namespace MARS.Admin.Api.Contracts;

public class AdminOperationResult<TData>(
    bool success = false,
    string? message = null,
    TData data = default!
) : AdminOperationResult(success, message)
{
    public new TData Data { get; set; } = data;

    public static AdminOperationResult<TData> Ok(string? message = null, TData data = default!) =>
        new(true, message, data);

    public static AdminOperationResult<TData> Bad(string? message = null, TData data = default!) =>
        new(false, message, data);

    public static AdminOperationResult<TData> Some(
        bool success = false,
        string? message = null,
        TData data = default!
    ) => new(success, message, data);

    public static implicit operator TData(AdminOperationResult<TData> AdminOperationResult) =>
        AdminOperationResult.Data;
}
