using System.Net;

namespace MARS.Shared.Kernel;

// TODO(#0): rename duplicate model/contract; see <see cref="MARS.Admin.Api.Contracts.OperationResult`1"/>.
public class OperationResult<T>
{
    public bool Success { get; set; }
    public T? Result { get; set; }
    public string? ErrorMessage { get; set; }
    public HttpStatusCode StatusCode { get; set; }

    public static OperationResult<T> Ok(T result) =>
        new()
        {
            Success = true,
            Result = result,
            StatusCode = HttpStatusCode.OK,
        };

    public static OperationResult<T> Fail(
        string error,
        HttpStatusCode statusCode = HttpStatusCode.BadRequest
    ) =>
        new()
        {
            Success = false,
            ErrorMessage = error,
            StatusCode = statusCode,
        };
}
