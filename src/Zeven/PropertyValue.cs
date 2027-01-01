using System.Runtime.InteropServices;
using Zeven.Interop;

namespace Zeven;

/// <summary>
/// <c>default(PropertyValue)</c> holds no value, and passing it to 7-Zip throws
/// <see cref="ArgumentException"/>.
/// </summary>
public readonly struct PropertyValue : IEquatable<PropertyValue>
{
    private enum ValueKind
    {
        None,
        UInt32,
        UInt64,
        Boolean,
        String,
    }

    private readonly ValueKind kind;
    private readonly ulong number;
    private readonly string? text;

    private PropertyValue(ValueKind kind, ulong number, string? text)
    {
        this.kind = kind;
        this.number = number;
        this.text = text;
    }

    public static implicit operator PropertyValue(uint value) => new(ValueKind.UInt32, value, null);

    public static implicit operator PropertyValue(ulong value) => new(ValueKind.UInt64, value, null);

    public static implicit operator PropertyValue(bool value) => new(ValueKind.Boolean, value ? 1ul : 0ul, null);

    /// <exception cref="ArgumentNullException"><paramref name="value"/> is null.</exception>
    public static implicit operator PropertyValue(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new(ValueKind.String, 0, value);
    }

    public static bool operator ==(PropertyValue left, PropertyValue right) => left.Equals(right);

    public static bool operator !=(PropertyValue left, PropertyValue right) => !left.Equals(right);

    internal static PropertyValue FromSize(long value) => value <= uint.MaxValue
        ? (PropertyValue)(uint)value
        : (PropertyValue)(ulong)value;

    internal PropVariant ToPropVariant()
    {
        var pv = new PropVariant();
        switch (this.kind)
        {
            case ValueKind.UInt32:
                pv.VarType = PropVariant.VT_UI4;
                pv.UIntValue = (uint)this.number;
                break;
            case ValueKind.UInt64:
                pv.VarType = PropVariant.VT_UI8;
                pv.ULongValue = this.number;
                break;
            case ValueKind.Boolean:
                pv.VarType = PropVariant.VT_BOOL;
                pv.BoolValue = (short)(this.number != 0 ? -1 : 0);
                break;
            case ValueKind.String:
                pv.VarType = PropVariant.VT_BSTR;
                pv.PointerValue = Marshal.StringToBSTR(this.text);
                break;
            default:
                throw new ArgumentException("The property value is default(PropertyValue) and holds no value.");
        }
        return pv;
    }

    public bool Equals(PropertyValue other) =>
        this.kind == other.kind
        && this.number == other.number
        && string.Equals(this.text, other.text, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is PropertyValue other && this.Equals(other);

    public override int GetHashCode() => HashCode.Combine(this.kind, this.number, this.text);

    public override string ToString() => this.kind switch
    {
        ValueKind.UInt32 => $"{this.number}u",
        ValueKind.UInt64 => $"{this.number}ul",
        ValueKind.Boolean => this.number != 0 ? "true" : "false",
        ValueKind.String => $"\"{this.text}\"",
        _ => "default",
    };
}
