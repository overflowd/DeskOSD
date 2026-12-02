using DeskOSD.App.Helpers;

namespace DeskOSD.Core.Tests;

public sealed class HexParserTests
{
    [Theory]
    [InlineData("10", 0x10)]
    [InlineData("0x10", 0x10)]
    [InlineData("0X10", 0x10)]
    [InlineData("d6", 0xD6)]
    [InlineData("0xD6", 0xD6)]
    [InlineData("  ff  ", 0xFF)]
    public void TryParseByte_ValidHex_ReturnsTrueAndValue(string input, byte expected)
    {
        Assert.True(HexParser.TryParseByte(input, out var actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("GG")]
    [InlineData("100")]
    [InlineData("0x1FF")]
    public void TryParseByte_InvalidInput_ReturnsFalse(string? input)
    {
        Assert.False(HexParser.TryParseByte(input, out _));
    }

    [Theory]
    [InlineData("75", 75)]
    [InlineData("0", 0)]
    [InlineData("0x11", 17)]
    [InlineData("0X0F", 15)]
    [InlineData("65535", 65535)]
    public void TryParseUShort_DecimalOrPrefixedHex_ReturnsTrueAndValue(string input, ushort expected)
    {
        Assert.True(HexParser.TryParseUShort(input, out var actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("-1")]
    [InlineData("70000")]
    [InlineData("0xZZ")]
    public void TryParseUShort_InvalidInput_ReturnsFalse(string? input)
    {
        Assert.False(HexParser.TryParseUShort(input, out _));
    }
}
