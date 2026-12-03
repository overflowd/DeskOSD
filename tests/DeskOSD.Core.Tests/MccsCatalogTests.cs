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

        Assert.Equal("Custom Setting #226", vendor.Name);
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
        Assert.Equal("HDMI-1", MccsCatalog.FormatOptionLabel(0x60, 0x11));
        Assert.Equal("DisplayPort-1", MccsCatalog.FormatOptionLabel(0x60, 0x0F));
        Assert.Equal("Preset 153", MccsCatalog.FormatOptionLabel(0x60, 0x99));

        Assert.Equal("Native (1:1)", MccsCatalog.FormatOptionLabel(0x86, 0x01));
        Assert.Equal("Aspect Ratio (Fit)", MccsCatalog.FormatOptionLabel(0x86, 0x02));
        Assert.Equal("Full Screen (Stretch)", MccsCatalog.FormatOptionLabel(0x86, 0x05));

        Assert.Equal("Default", MccsCatalog.FormatOptionLabel(0x72, 0x00));
        Assert.Equal("Gamma 2.2", MccsCatalog.FormatOptionLabel(0x72, 0x78));
        Assert.Equal("Gamma 2.2", MccsCatalog.FormatOptionLabel(0x72, 0x7800));
        Assert.Equal("Gamma Preset 5", MccsCatalog.FormatOptionLabel(0x72, 0x05));

        Assert.Equal("Neutral / Daylight (6500K)", MccsCatalog.FormatOptionLabel(0x14, 0x05));
        Assert.Equal("Slightly Cool (7500K)", MccsCatalog.FormatOptionLabel(0x14, 0x06));
        Assert.Equal("Locked (Buttons Disabled)", MccsCatalog.FormatOptionLabel(0xCA, 0x01));
        Assert.Equal("Unlocked (Buttons Enabled)", MccsCatalog.FormatOptionLabel(0xCA, 0x02));
    }

    [Fact]
    public void OsdLock_IsUniversalEnumSoItAlwaysRendersAsDropdown()
    {
        var osdLock = MccsCatalog.GetDefinition(0xCA);

        Assert.True(osdLock.IsUniversalEnum);
        Assert.Equal(VcpControlKind.NonContinuous, osdLock.ControlKind);
    }

    [Fact]
    public void ActiveControl_IsCategorizedUnderAdvancedAndMarkedProtocolInternal()
    {
        var activeControl = MccsCatalog.GetDefinition(0x52);

        Assert.Equal(VcpCategory.Advanced, activeControl.Category);
        Assert.True(activeControl.IsProtocolInternal);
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
