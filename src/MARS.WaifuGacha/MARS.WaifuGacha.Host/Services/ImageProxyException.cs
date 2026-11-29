using System.Net;
using System.Net.Sockets;

namespace MARS.WaifuGacha.Host.Services;

public sealed class ImageProxyException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
