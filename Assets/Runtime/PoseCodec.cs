using System;
using UnityEngine;

public static class PoseCodec
{
    public const int FrameSize = 28;

    public static byte[] Encode(Vector3 position, Quaternion rotation)
    {
        var buffer = new byte[FrameSize];
        var span = buffer.AsSpan();
        BitConverter.TryWriteBytes(span.Slice(0, 4), position.x);
        BitConverter.TryWriteBytes(span.Slice(4, 4), position.y);
        BitConverter.TryWriteBytes(span.Slice(8, 4), position.z);
        BitConverter.TryWriteBytes(span.Slice(12, 4), rotation.x);
        BitConverter.TryWriteBytes(span.Slice(16, 4), rotation.y);
        BitConverter.TryWriteBytes(span.Slice(20, 4), rotation.z);
        BitConverter.TryWriteBytes(span.Slice(24, 4), rotation.w);
        return buffer;
    }

    public static bool TryDecode(byte[] data, out Vector3 position, out Quaternion rotation)
    {
        if (data == null || data.Length != FrameSize)
        {
            position = default;
            rotation = default;
            return false;
        }

        var span = new ReadOnlySpan<byte>(data);
        position = new Vector3(
            BitConverter.ToSingle(span.Slice(0, 4)),
            BitConverter.ToSingle(span.Slice(4, 4)),
            BitConverter.ToSingle(span.Slice(8, 4)));
        rotation = new Quaternion(
            BitConverter.ToSingle(span.Slice(12, 4)),
            BitConverter.ToSingle(span.Slice(16, 4)),
            BitConverter.ToSingle(span.Slice(20, 4)),
            BitConverter.ToSingle(span.Slice(24, 4)));
        return true;
    }
}
