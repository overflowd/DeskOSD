using DeskOSD.Core.Mccs;
using DeskOSD.Core.Models;

namespace DeskOSD.Core.Tests;

public sealed class MccsCatalogTests
{
    [Fact]
    public void GetDefinition_KnownStandardCodes_ReturnsExpectedCategoryAndKind()
    {
        var brightness = MccsCatalog.GetDefinition(0x10);
        Assert.Equal("Brightness", brightness.Name);
        Assert.Equal(VcpCategory.Display, brightness.Category);
        Assert.Equal(VcpControlKind.Continuous, brightness.ControlKind);
        Assert.False(brightness.RequiresConfirmation);

        var colorPreset = MccsCatalog.GetDefinition(0x14);
        Assert.Equal(VcpCategory.Color, colorPreset.Category);
        Assert.Equal(VcpControlKind.NonContinuous, colorPreset.ControlKind);

        var inputSource = MccsCatalog.GetDefinition(0x60);
        Assert.Equal(VcpCategory.InputAudio, inputSource.Category);
        Assert.Equal(VcpControlKind.NonContinuous, inputSource.ControlKind);
        Assert.True(inputSource.RequiresConfirmation);

        var factoryReset = MccsCatalog.GetDefinition(0x04);
        Assert.Equal(VcpCategory.InputAudio, factoryReset.Category);
        Assert.Equal(VcpControlKind.WriteOnly, factoryReset.ControlKind);
        Assert.True(factoryReset.RequiresConfirmation);
    }

    [Fact]
    public void GetDefinition_UnknownVendorCode_ReturnsAdvancedVendorDefinition()
    {
        var vendor = MccsCatalog.GetDefinition(0xE2);

        Assert.Equal("Vendor Feature (0xE2)", vendor.Name);
        Assert.Equal(VcpCategory.Advanced, vendor.Category);
    }

    [Fact]
    public void RequiresConfirmationForValue_PowerMode_OnlyConfirmsNonOnStates()
    {
        Assert.False(MccsCatalog.RequiresConfirmationForValue(0xD6, 0x01));
        Assert.True(MccsCatalog.RequiresConfirmationForValue(0xD6, 0x02));
        Assert.True(MccsCatalog.RequiresConfirmationForValue(0xD6, 0x04));
        Assert.True(MccsCatalog.RequiresConfirmationForValue(0xD6, 0x05));
    }

    [Fact]
    public void FormatOptionLabel_KnownAndUnknownValues_FormatsCleanly()
    {
        Assert.Equal("HDMI-1 (0x11)", MccsCatalog.FormatOptionLabel(0x60, 0x11));
        Assert.Equal("DisplayPort-1 (0x0F)", MccsCatalog.FormatOptionLabel(0x60, 0x0F));
        Assert.Equal("Option 0x99", MccsCatalog.FormatOptionLabel(0x60, 0x99));
    }

    [Fact]
    public void FallbackProbeCodes_ContainsAll12SpecCodes()
    {
        var expected = new byte[] { 0x10, 0x12, 0x14, 0x16, 0x18, 0x1A, 0x60, 0x62, 0x87, 0x8D, 0xDC, 0xD6 };

        Assert.Equal(expected.Length, MccsCatalog.FallbackProbeCodes.Count);
        foreach (var code in expected)
        {
            Assert.Contains(code, MccsCatalog.FallbackProbeCodes);
        }
    }
}
