using System.Buffers.Binary;
using System.Buffers.Text;

namespace TaskHive.Sync;

public static class SyncCursor
{
    private const int EncodedLength = 11;

    public static string Encode(ulong changeSeq)
    {
        Span<byte> bytes = stackalloc byte[sizeof(ulong)];
        BinaryPrimitives.WriteUInt64BigEndian(bytes, changeSeq);

        return Base64Url.EncodeToString(bytes);
    }

    public static bool TryDecode(string? cursor, out ulong changeSeq)
    {
        changeSeq = 0;
        if (string.IsNullOrEmpty(cursor))
        {
            return true;
        }

        Span<byte> bytes = stackalloc byte[sizeof(ulong)];
        if (cursor.Length != EncodedLength
            || !Base64Url.TryDecodeFromChars(cursor, bytes, out var written)
            || written != sizeof(ulong))
        {
            return false;
        }

        changeSeq = BinaryPrimitives.ReadUInt64BigEndian(bytes);
        return true;
    }
}
