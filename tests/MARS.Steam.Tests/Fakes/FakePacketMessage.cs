using SteamKit2;

namespace MARS.Steam.Tests.Fakes;

/// <summary>Пакет SteamKit2 для проверки обработчика сырых сообщений.</summary>
internal sealed class FakePacketMessage(EMsg msgType, byte[]? data = null) : IPacketMsg
{
    private readonly byte[] _data = data ?? [];

    public bool IsProto => true;

    public EMsg MsgType { get; } = msgType;

    public ulong TargetJobID => ulong.MaxValue;

    public ulong SourceJobID => ulong.MaxValue;

    public byte[] GetData() => _data;
}
