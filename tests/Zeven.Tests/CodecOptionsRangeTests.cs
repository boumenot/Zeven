using Zeven.Interop;

namespace Zeven.Tests;

public class CodecOptionsRangeTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void Lz4Options_LevelOutOfRange_Throws(int level)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Lz4Options { Level = level });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(12)]
    public void Lz4Options_LevelInRange_SendsLevel(int level)
    {
        var options = new Lz4Options { Level = level };

        Assert.Equal((uint)level, options.GetProperties()[CoderPropId.Level]);
    }

    [Fact]
    public void Lz4Options_DefaultLevel_IsThree()
    {
        Assert.Equal(3u, new Lz4Options().GetProperties()[CoderPropId.Level]);
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(long.MinValue)]
    public void Lzma2Options_NegativeDictionarySize_Throws(long dictionarySize)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Lzma2Options { DictionarySize = dictionarySize });
    }

    [Theory]
    [InlineData(0L, 0u)]
    [InlineData(1L << 20, 1u << 20)]
    [InlineData(uint.MaxValue, uint.MaxValue)]
    public void Lzma2Options_DictionarySizeWithinUInt32_SendsUInt32(long dictionarySize, uint expected)
    {
        var options = new Lzma2Options { DictionarySize = dictionarySize };

        Assert.Equal(expected, options.GetProperties()[CoderPropId.DictionarySize]);
    }

    [Fact]
    public void Lzma2Options_DictionarySizeAboveUInt32_SendsUInt64()
    {
        var options = new Lzma2Options { DictionarySize = (long)uint.MaxValue + 1 };

        Assert.Equal((ulong)uint.MaxValue + 1, options.GetProperties()[CoderPropId.DictionarySize]);
    }

    [Fact]
    public void Lzma2Options_NullDictionarySize_SendsNoProperty()
    {
        var options = new Lzma2Options { DictionarySize = null };

        Assert.False(options.GetProperties().ContainsKey(CoderPropId.DictionarySize));
    }
}
