using DeskOSD.Core.Mccs;

namespace DeskOSD.Core.Tests;

public sealed class MccsCapabilitiesParserTests
{
    [Fact]
    public void Parse_StandardCapabilitiesString_ExtractsModelMccsVersionAndAllVcpCodes()
    {
        const string raw = "(prot(monitor)type(LCD)model(U2723QE)cmds(01 02 03)vcp(04 10 12 14(05 08 0B) 60(0F 11 12) D6(01 04 05) E0(00 01))mccs_ver(2.1))";

        var parsed = MccsCapabilitiesParser.Parse(raw);

        Assert.Equal("U2723QE", parsed.Model);
        Assert.Equal("2.1", parsed.MccsVersion);
        Assert.Equal(7, parsed.VcpCodes.Count);
        Assert.Empty(parsed.VcpCodes[0x10]);
        Assert.Equal(new ushort[] { 0x05, 0x08, 0x0B }, parsed.VcpCodes[0x14]);
        Assert.Equal(new ushort[] { 0x0F, 0x11, 0x12 }, parsed.VcpCodes[0x60]);
        Assert.Equal(new ushort[] { 0x01, 0x04, 0x05 }, parsed.VcpCodes[0xD6]);
        Assert.Equal(new ushort[] { 0x00, 0x01 }, parsed.VcpCodes[0xE0]);
    }

    [Fact]
    public void Parse_MalformedMixedCaseAndExtraWhitespace_StillParsesVcpEntries()
    {
        const string raw = "prot(monitor)  model( Test Display )   vcp( 10\t12   60( 0f   11 )  e2(0a 0B) ) mccs_ver(2.2)";

        var parsed = MccsCapabilitiesParser.Parse(raw);

        Assert.Equal("Test Display", parsed.Model);
        Assert.Equal("2.2", parsed.MccsVersion);
        Assert.True(parsed.VcpCodes.ContainsKey(0x10));
        Assert.True(parsed.VcpCodes.ContainsKey(0x12));
        Assert.Equal(new ushort[] { 0x0F, 0x11 }, parsed.VcpCodes[0x60]);
        Assert.Equal(new ushort[] { 0x0A, 0x0B }, parsed.VcpCodes[0xE2]);
    }

    [Fact]
    public void Parse_TruncatedOrUnbalancedVcpBlock_RecoversCompleteCodesBeforeTruncation()
    {
        const string raw = "(prot(monitor)vcp(10 12 60(0F 11";

        var parsed = MccsCapabilitiesParser.Parse(raw);

        Assert.True(parsed.VcpCodes.ContainsKey(0x10));
        Assert.True(parsed.VcpCodes.ContainsKey(0x12));
        Assert.True(parsed.VcpCodes.ContainsKey(0x60));
        Assert.Equal(new ushort[] { 0x0F, 0x11 }, parsed.VcpCodes[0x60]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("(prot(monitor)type(LCD))")]
    [InlineData("garbage without parens")]
    public void Parse_EmptyNullOrMissingVcpSection_ReturnsEmptyVcpDictionary(string? raw)
    {
        var parsed = MccsCapabilitiesParser.Parse(raw);

        Assert.Empty(parsed.VcpCodes);
    }
}
