using System.Buffers.Binary;
using System.Collections;
using System.Text;

namespace MARS.Tekken.Infrastructure.Cosmos;

/// <summary>Минимальный MessagePack-кодек для конверта и payload Cosmos API.</summary>
internal static class MsgPackCodec
{
    public static byte[] Encode(object? value)
    {
        using var stream = new MemoryStream();
        Write(stream, value);
        return stream.ToArray();
    }

    public static object? Decode(ReadOnlySpan<byte> bytes, out int consumed)
    {
        var offset = 0;
        var result = Read(bytes, ref offset);
        consumed = offset;
        return result;
    }

    private static void Write(Stream stream, object? value)
    {
        switch (value)
        {
            case null:
                stream.WriteByte(0xc0);
                break;
            case bool boolean:
                stream.WriteByte(boolean ? (byte)0xc3 : (byte)0xc2);
                break;
            case int integer:
                WriteInteger(stream, integer);
                break;
            case long longInteger:
                WriteInteger(stream, longInteger);
                break;
            case string text:
                WriteString(stream, text);
                break;
            case IDictionary dictionary:
                WriteMapHeader(stream, dictionary.Count);
                foreach (DictionaryEntry entry in dictionary)
                {
                    Write(stream, entry.Key);
                    Write(stream, entry.Value);
                }
                break;
            case IEnumerable enumerable:
                var items = enumerable.Cast<object?>().ToList();
                WriteArrayHeader(stream, items.Count);
                foreach (var item in items)
                {
                    Write(stream, item);
                }
                break;
            default:
                throw new NotSupportedException(
                    $"MessagePack: неподдерживаемый тип {value.GetType().Name}."
                );
        }
    }

    private static void WriteInteger(Stream stream, long value)
    {
        if (value is >= 0 and <= 127)
        {
            stream.WriteByte((byte)value);
            return;
        }

        if (value is >= -32 and < 0)
        {
            stream.WriteByte((byte)(256 + value));
            return;
        }

        // Положительные значения пишем беззнаковыми: Cosmos API отвергает
        // опкод, закодированный как int64 ("API番号が不正です").
        if (value >= 0)
        {
            WriteUnsigned(stream, value);
            return;
        }

        stream.WriteByte(0xd3);
        Span<byte> buffer = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(buffer, value);
        stream.Write(buffer);
    }

    private static void WriteUnsigned(Stream stream, long value)
    {
        if (value <= byte.MaxValue)
        {
            stream.WriteByte(0xcc);
            stream.WriteByte((byte)value);
            return;
        }

        if (value <= ushort.MaxValue)
        {
            stream.WriteByte(0xcd);
            Span<byte> two = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(two, (ushort)value);
            stream.Write(two);
            return;
        }

        if (value <= uint.MaxValue)
        {
            stream.WriteByte(0xce);
            Span<byte> four = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(four, (uint)value);
            stream.Write(four);
            return;
        }

        stream.WriteByte(0xcf);
        Span<byte> eight = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64BigEndian(eight, (ulong)value);
        stream.Write(eight);
    }

    private static void WriteString(Stream stream, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);

        if (bytes.Length < 32)
        {
            stream.WriteByte((byte)(0xa0 | bytes.Length));
        }
        else if (bytes.Length < 256)
        {
            stream.WriteByte(0xd9);
            stream.WriteByte((byte)bytes.Length);
        }
        else if (bytes.Length <= ushort.MaxValue)
        {
            stream.WriteByte(0xda);
            Span<byte> buffer = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(buffer, (ushort)bytes.Length);
            stream.Write(buffer);
        }
        else
        {
            stream.WriteByte(0xdb);
            Span<byte> buffer = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(buffer, (uint)bytes.Length);
            stream.Write(buffer);
        }

        stream.Write(bytes);
    }

    private static void WriteArrayHeader(Stream stream, int count)
    {
        if (count < 16)
        {
            stream.WriteByte((byte)(0x90 | count));
        }
        else if (count <= ushort.MaxValue)
        {
            stream.WriteByte(0xdc);
            Span<byte> buffer = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(buffer, (ushort)count);
            stream.Write(buffer);
        }
        else
        {
            stream.WriteByte(0xdd);
            Span<byte> buffer = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(buffer, (uint)count);
            stream.Write(buffer);
        }
    }

    private static void WriteMapHeader(Stream stream, int count)
    {
        if (count < 16)
        {
            stream.WriteByte((byte)(0x80 | count));
        }
        else
        {
            stream.WriteByte(0xde);
            Span<byte> buffer = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(buffer, (ushort)count);
            stream.Write(buffer);
        }
    }

    private static object? Read(ReadOnlySpan<byte> bytes, ref int offset)
    {
        if (offset >= bytes.Length)
        {
            throw new InvalidOperationException("MessagePack: неожиданный конец данных.");
        }

        var code = bytes[offset++];

        if (code < 0x80)
        {
            return (long)code;
        }

        if (code >= 0xe0)
        {
            return (long)(sbyte)code;
        }

        if (code is >= 0x80 and <= 0x8f)
        {
            return ReadMap(bytes, ref offset, code & 0x0f);
        }

        if (code is >= 0x90 and <= 0x9f)
        {
            return ReadArray(bytes, ref offset, code & 0x0f);
        }

        if (code is >= 0xa0 and <= 0xbf)
        {
            return ReadString(bytes, ref offset, code & 0x1f);
        }

        switch (code)
        {
            case 0xc0:
                return null;
            case 0xc2:
                return false;
            case 0xc3:
                return true;
            case 0xc4:
                return ReadBinary(bytes, ref offset, bytes[offset++]);
            case 0xc5:
            {
                var length = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(offset, 2));
                offset += 2;
                return ReadBinary(bytes, ref offset, length);
            }
            case 0xc6:
            {
                var length = BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(offset, 4));
                offset += 4;
                return ReadBinary(bytes, ref offset, (int)length);
            }
            case 0xca:
            {
                var value = BinaryPrimitives.ReadSingleBigEndian(bytes.Slice(offset, 4));
                offset += 4;
                return (double)value;
            }
            case 0xcb:
            {
                var value = BinaryPrimitives.ReadDoubleBigEndian(bytes.Slice(offset, 8));
                offset += 8;
                return value;
            }
            case 0xcc:
            {
                var value = bytes[offset++];
                return (long)value;
            }
            case 0xcd:
            {
                var value = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(offset, 2));
                offset += 2;
                return (long)value;
            }
            case 0xce:
            {
                var value = BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(offset, 4));
                offset += 4;
                return (long)value;
            }
            case 0xcf:
            {
                var value = BinaryPrimitives.ReadUInt64BigEndian(bytes.Slice(offset, 8));
                offset += 8;
                return unchecked((long)value);
            }
            case 0xd0:
            {
                var value = (sbyte)bytes[offset++];
                return (long)value;
            }
            case 0xd1:
            {
                var value = BinaryPrimitives.ReadInt16BigEndian(bytes.Slice(offset, 2));
                offset += 2;
                return (long)value;
            }
            case 0xd2:
            {
                var value = BinaryPrimitives.ReadInt32BigEndian(bytes.Slice(offset, 4));
                offset += 4;
                return (long)value;
            }
            case 0xd3:
            {
                var value = BinaryPrimitives.ReadInt64BigEndian(bytes.Slice(offset, 8));
                offset += 8;
                return value;
            }
            case 0xd9:
                return ReadString(bytes, ref offset, bytes[offset++]);
            case 0xda:
            {
                var length = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(offset, 2));
                offset += 2;
                return ReadString(bytes, ref offset, length);
            }
            case 0xdb:
            {
                var length = BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(offset, 4));
                offset += 4;
                return ReadString(bytes, ref offset, (int)length);
            }
            case 0xdc:
            {
                var count = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(offset, 2));
                offset += 2;
                return ReadArray(bytes, ref offset, count);
            }
            case 0xdd:
            {
                var count = BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(offset, 4));
                offset += 4;
                return ReadArray(bytes, ref offset, (int)count);
            }
            case 0xde:
            {
                var count = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(offset, 2));
                offset += 2;
                return ReadMap(bytes, ref offset, count);
            }
            case 0xdf:
            {
                var count = BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(offset, 4));
                offset += 4;
                return ReadMap(bytes, ref offset, (int)count);
            }
            default:
                throw new InvalidOperationException(
                    $"MessagePack: код 0x{code:x2} не поддерживается."
                );
        }
    }

    private static Dictionary<string, object?> ReadMap(
        ReadOnlySpan<byte> bytes,
        ref int offset,
        int count
    )
    {
        var map = new Dictionary<string, object?>(count, StringComparer.Ordinal);

        for (var index = 0; index < count; index++)
        {
            var key = Read(bytes, ref offset)?.ToString() ?? string.Empty;
            map[key] = Read(bytes, ref offset);
        }

        return map;
    }

    private static List<object?> ReadArray(ReadOnlySpan<byte> bytes, ref int offset, int count)
    {
        var list = new List<object?>(count);

        for (var index = 0; index < count; index++)
        {
            list.Add(Read(bytes, ref offset));
        }

        return list;
    }

    private static string ReadString(ReadOnlySpan<byte> bytes, ref int offset, int length)
    {
        var value = Encoding.UTF8.GetString(bytes.Slice(offset, length));
        offset += length;
        return value;
    }

    private static byte[] ReadBinary(ReadOnlySpan<byte> bytes, ref int offset, int length)
    {
        var value = bytes.Slice(offset, length).ToArray();
        offset += length;
        return value;
    }
}
