using System.Buffers.Binary;
using System.Globalization;

namespace ForagerCraftingAccelerator.Core.MemoryScanner;

public enum ScanValueType
{
    Byte = 0,
    Int16 = 1,
    Int32 = 2,
    Int64 = 3,
    Float = 4,
    Double = 5,
    Pointer = 6
}

/// <summary>
/// Little-endian value codecs for all 7 supported scanner types.
/// Always uses targetPointerSize (4 for x86, 8 for x64), never host IntPtr.Size.
/// </summary>
public static class ScanValueCodec
{
    public static int GetSize(ScanValueType type, int targetPointerSize) => type switch
    {
        ScanValueType.Byte => 1,
        ScanValueType.Int16 => 2,
        ScanValueType.Int32 => 4,
        ScanValueType.Int64 => 8,
        ScanValueType.Float => 4,
        ScanValueType.Double => 8,
        ScanValueType.Pointer => targetPointerSize == 8 ? 8 : 4,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    public static bool TryParseText(string text, ScanValueType type, int targetPointerSize, out byte[] bytes)
    {
        bytes = [];
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string trimmed = text.Trim();
        switch (type)
        {
            case ScanValueType.Byte:
                if (byte.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out byte b))
                {
                    bytes = [b];
                    return true;
                }
                return false;

            case ScanValueType.Int16:
                if (short.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out short s))
                {
                    bytes = new byte[2];
                    BinaryPrimitives.WriteInt16LittleEndian(bytes, s);
                    return true;
                }
                return false;

            case ScanValueType.Int32:
                if (int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i32))
                {
                    bytes = new byte[4];
                    BinaryPrimitives.WriteInt32LittleEndian(bytes, i32);
                    return true;
                }
                return false;

            case ScanValueType.Int64:
                if (long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out long i64))
                {
                    bytes = new byte[8];
                    BinaryPrimitives.WriteInt64LittleEndian(bytes, i64);
                    return true;
                }
                return false;

            case ScanValueType.Float:
                if (float.TryParse(trimmed, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out float f) &&
                    float.IsFinite(f))
                {
                    bytes = new byte[4];
                    BinaryPrimitives.WriteSingleLittleEndian(bytes, f);
                    return true;
                }
                return false;

            case ScanValueType.Double:
                if (double.TryParse(trimmed, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out double d) &&
                    double.IsFinite(d))
                {
                    bytes = new byte[8];
                    BinaryPrimitives.WriteDoubleLittleEndian(bytes, d);
                    return true;
                }
                return false;

            case ScanValueType.Pointer:
            {
                bool isHex = trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
                string numPart = isHex ? trimmed[2..] : trimmed;
                NumberStyles style = isHex ? NumberStyles.HexNumber : NumberStyles.Integer;
                if (targetPointerSize == 8)
                {
                    if (ulong.TryParse(numPart, style, CultureInfo.InvariantCulture, out ulong p64))
                    {
                        bytes = new byte[8];
                        BinaryPrimitives.WriteUInt64LittleEndian(bytes, p64);
                        return true;
                    }
                }
                else
                {
                    if (uint.TryParse(numPart, style, CultureInfo.InvariantCulture, out uint p32))
                    {
                        bytes = new byte[4];
                        BinaryPrimitives.WriteUInt32LittleEndian(bytes, p32);
                        return true;
                    }
                }
                return false;
            }

            default:
                return false;
        }
    }

    public static string FormatValue(ReadOnlySpan<byte> bytes, ScanValueType type, int targetPointerSize)
    {
        return type switch
        {
            ScanValueType.Byte => bytes[0].ToString(CultureInfo.InvariantCulture),
            ScanValueType.Int16 => BinaryPrimitives.ReadInt16LittleEndian(bytes).ToString(CultureInfo.InvariantCulture),
            ScanValueType.Int32 => BinaryPrimitives.ReadInt32LittleEndian(bytes).ToString(CultureInfo.InvariantCulture),
            ScanValueType.Int64 => BinaryPrimitives.ReadInt64LittleEndian(bytes).ToString(CultureInfo.InvariantCulture),
            ScanValueType.Float => BinaryPrimitives.ReadSingleLittleEndian(bytes).ToString("G7", CultureInfo.InvariantCulture),
            ScanValueType.Double => BinaryPrimitives.ReadDoubleLittleEndian(bytes).ToString("G15", CultureInfo.InvariantCulture),
            ScanValueType.Pointer => targetPointerSize == 8
                ? $"0x{BinaryPrimitives.ReadUInt64LittleEndian(bytes):X16}"
                : $"0x{BinaryPrimitives.ReadUInt32LittleEndian(bytes):X8}",
            _ => string.Empty
        };
    }

    public static double ToComparableDouble(ReadOnlySpan<byte> bytes, ScanValueType type, int targetPointerSize) => type switch
    {
        ScanValueType.Byte => bytes[0],
        ScanValueType.Int16 => BinaryPrimitives.ReadInt16LittleEndian(bytes),
        ScanValueType.Int32 => BinaryPrimitives.ReadInt32LittleEndian(bytes),
        ScanValueType.Int64 => BinaryPrimitives.ReadInt64LittleEndian(bytes),
        ScanValueType.Float => BinaryPrimitives.ReadSingleLittleEndian(bytes),
        ScanValueType.Double => BinaryPrimitives.ReadDoubleLittleEndian(bytes),
        ScanValueType.Pointer => targetPointerSize == 8
            ? BinaryPrimitives.ReadUInt64LittleEndian(bytes)
            : BinaryPrimitives.ReadUInt32LittleEndian(bytes),
        _ => double.NaN
    };
}
