using Zeven.Interop;

namespace Zeven.Tests;

public class PropertyValueTests
{
    [Fact]
    public void Equals_SameNumberDifferentWidth_IsFalse()
    {
        Assert.NotEqual((PropertyValue)9u, (PropertyValue)9ul);
    }

    [Fact]
    public void SevenZipCreateOptions_SendsEachValueKind()
    {
        var options = new SevenZipCreateOptions
        {
            Level = 9,
            Method = "LZMA2",
            Solid = true,
            NumThreads = 4,
            EncryptHeaders = false,
        };

        (string, PropertyValue)[] expected =
        [
            (ArchivePropName.Level, 9u),
            (ArchivePropName.Method, "LZMA2"),
            (ArchivePropName.Solid, true),
            (ArchivePropName.NumThreads, 4u),
            (ArchivePropName.EncryptHeaders, false),
        ];
        Assert.Equal(expected, options.GetProperties());
    }

    [Fact]
    public void Lzma2Options_SendsUInt32Tuning()
    {
        var props = new Lzma2Options { NumFastBytes = 64, NumThreads = 2, Algorithm = 1 }.GetProperties();

        Assert.Equal((PropertyValue)64u, props[CoderPropId.NumFastBytes]);
        Assert.Equal((PropertyValue)2u, props[CoderPropId.NumThreads]);
        Assert.Equal((PropertyValue)1u, props[CoderPropId.Algorithm]);
    }

    [Fact]
    public void PpmdOptions_MemorySizeAboveUInt32_SendsUInt64()
    {
        var props = new PpmdOptions { MemorySize = (long)uint.MaxValue + 1 }.GetProperties();

        Assert.Equal((PropertyValue)((ulong)uint.MaxValue + 1), props[CoderPropId.UsedMemorySize]);
    }

    [Fact]
    public void ToPropVariant_UInt32_IsVtUI4()
    {
        var pv = ((PropertyValue)uint.MaxValue).ToPropVariant();

        Assert.Equal(PropVariant.VT_UI4, pv.VarType);
        Assert.Equal(uint.MaxValue, pv.UIntValue);
    }

    [Fact]
    public void ToPropVariant_UInt64_IsVtUI8()
    {
        var pv = ((PropertyValue)ulong.MaxValue).ToPropVariant();

        Assert.Equal(PropVariant.VT_UI8, pv.VarType);
        Assert.Equal(ulong.MaxValue, pv.ULongValue);
    }

    [Theory]
    [InlineData(true, (short)-1)]
    [InlineData(false, (short)0)]
    public void ToPropVariant_Bool_IsVariantBool(bool value, short expected)
    {
        var pv = ((PropertyValue)value).ToPropVariant();

        Assert.Equal(PropVariant.VT_BOOL, pv.VarType);
        Assert.Equal(expected, pv.BoolValue);
    }

    [Fact]
    public void ToPropVariant_String_IsVtBstr()
    {
        var pv = ((PropertyValue)"LZMA2").ToPropVariant();
        try
        {
            Assert.Equal(PropVariant.VT_BSTR, pv.VarType);
            Assert.Equal("LZMA2", pv.GetBstr());
        }
        finally
        {
            pv.FreeBstr();
        }
    }

    [Fact]
    public void ToPropVariant_Default_Throws()
    {
        Assert.Throws<ArgumentException>(() => default(PropertyValue).ToPropVariant());
    }

    [Fact]
    public void FromNullString_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => (PropertyValue)(string)null!);
    }
}
