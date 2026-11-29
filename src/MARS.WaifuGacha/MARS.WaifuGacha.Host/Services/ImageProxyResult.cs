using System.Net;
using System.Net.Sockets;

namespace MARS.WaifuGacha.Host.Services;

public sealed record ImageProxyResult(byte[] Bytes, string ContentType);
