using System.Net;

namespace MARS.Shared.Kernel;

// TODO(#0): rename duplicate model/contract; see <see cref="MARS.Admin.Api.Contracts.OperationResult"/>.
public class OperationResult
{
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public HttpStatusCode StatusCode { get; set; }

    public static OperationResult Ok() => new() { Success = true, StatusCode = HttpStatusCode.OK };

    public static OperationResult Fail(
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
