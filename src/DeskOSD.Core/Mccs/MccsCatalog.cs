using System.Globalization;
using DeskOSD.Core.Models;

namespace DeskOSD.Core.Mccs;

public static class MccsCatalog
{
    private static readonly IReadOnlyDictionary<ushort, string> EmptyValues = new Dictionary<ushort, string>();

    private static readonly IReadOnlyDictionary<ushort, string> InputSourceValues = new Dictionary<ushort, string>
    {
        [0x01] = "VGA-1",
        [0x02] = "VGA-2",
        [0x03] = "DVI-1",
        [0x04] = "DVI-2",
        [0x05] = "Composite-1",
        [0x06] = "Composite-2",
        [0x07] = "S-Video-1",
        [0x08] = "S-Video-2",
        [0x09] = "Tuner-1",
        [0x0A] = "Tuner-2",
        [0x0B] = "Tuner-3",
        [0x0C] = "Component-1",
        [0x0D] = "Component-2",
        [0x0E] = "Component-3",
        [0x0F] = "DisplayPort-1",
        [0x10] = "DisplayPort-2",
        [0x11] = "HDMI-1",
        [0x12] = "HDMI-2",
        [0x13] = "HDMI-3",
        [0x14] = "HDMI-4",
        [0x19] = "USB-C / DP-Alt",
        [0x1A] = "USB-C 2",
        [0x1B] = "USB-C",
        [0x1C] = "Thunderbolt / USB-C"
    };

    private static readonly IReadOnlyDictionary<ushort, string> ColorPresetValues = new Dictionary<ushort, string>
    {
        [0x00] = "Default",
        [0x01] = "sRGB (Standard Color)",
        [0x02] = "Native (Monitor Default)",
        [0x03] = "Very Warm (4000K)",
        [0x04] = "Warm (5000K)",
        [0x05] = "Neutral / Daylight (6500K)",
        [0x06] = "Slightly Cool (7500K)",
        [0x07] = "Cool (8200K)",
        [0x08] = "Very Cool (9300K)",
        [0x09] = "Blue-Tinted Cool (10000K)",
        [0x0A] = "Ultra Cool (11500K)",
        [0x0B] = "Custom Color 1",
        [0x0C] = "Custom Color 2",
        [0x0D] = "Custom Color 3"
    };

    private static readonly IReadOnlyDictionary<ushort, string> DisplayModeValues = new Dictionary<ushort, string>
    {
        [0x00] = "Standard / Default",
        [0x01] = "Productivity",
        [0x02] = "Mixed",
        [0x03] = "Movie",
        [0x04] = "User Defined",
        [0x05] = "Games",
        [0x06] = "Sports",
        [0x07] = "Professional",
        [0x08] = "Standard (Low Power)",
        [0x09] = "Standard (Bright)",
        [0x0A] = "Demonstration",
        [0x0B] = "Dynamic Contrast",
        [0x0C] = "sRGB",
        [0x0D] = "Reading / Low Blue Light",
        [0x0E] = "HDR",
        [0x0F] = "Custom"
    };

    private static readonly IReadOnlyDictionary<ushort, string> DisplayScalingValues = new Dictionary<ushort, string>
    {
        [0x01] = "Native (1:1)",
        [0x02] = "Aspect Ratio (Fit)",
        [0x03] = "Max Vertical (Keep Aspect)",
        [0x04] = "Max Horizontal (Keep Aspect)",
        [0x05] = "Full Screen (Stretch)",
        [0x06] = "Max Horizontal (Stretch)",
        [0x07] = "Linear Expansion",
        [0x08] = "Non-Linear Expansion",
        [0x09] = "Fill Screen",
        [0x0A] = "Aspect Ratio"
    };

    private static readonly IReadOnlyDictionary<ushort, string> ScreenOrientationValues = new Dictionary<ushort, string>
    {
        [0x01] = "0° (Landscape)",
        [0x02] = "90° (Portrait)",
        [0x03] = "180° (Landscape Flipped)",
        [0x04] = "270° (Portrait Flipped)"
    };

    private static readonly IReadOnlyDictionary<ushort, string> ScanModeValues = new Dictionary<ushort, string>
    {
        [0x00] = "Normal",
        [0x01] = "Underscan",
        [0x02] = "Overscan",
        [0x03] = "Widescreen"
    };

    private static readonly IReadOnlyDictionary<ushort, string> ImageModeValues = new Dictionary<ushort, string>
    {
        [0x00] = "Default",
        [0x01] = "Full",
        [0x02] = "Zoom",
        [0x03] = "Squeeze",
        [0x04] = "Variable"
    };

    private static readonly IReadOnlyDictionary<ushort, string> StereoVideoValues = new Dictionary<ushort, string>
    {
        [0x00] = "Off (2D)",
        [0x01] = "Field Sequential (Right First)",
        [0x02] = "Field Sequential (Left First)",
        [0x03] = "2-Way Interleaved (Right First)",
        [0x04] = "2-Way Interleaved (Left First)",
        [0x05] = "4-Way Interleaved (Display 0)",
        [0x06] = "4-Way Interleaved (Display 1)",
        [0x07] = "Side-by-Side"
    };

    private static readonly IReadOnlyDictionary<ushort, string> SubPixelLayoutValues = new Dictionary<ushort, string>
    {
        [0x01] = "RGB Vertical Stripe",
        [0x02] = "RGB Horizontal Stripe",
        [0x03] = "BGR Vertical Stripe",
        [0x04] = "BGR Horizontal Stripe",
        [0x05] = "Quad-Pixel (RGGB)",
        [0x06] = "Quad-Pixel (GRBG)",
        [0x07] = "Delta (Triad)",
        [0x08] = "Mosaic"
    };

    private static readonly IReadOnlyDictionary<ushort, string> SourceColorCodingValues = new Dictionary<ushort, string>
    {
        [0x01] = "RGB",
        [0x02] = "YPbPr (BT.601)",
        [0x03] = "YPbPr (BT.709)",
        [0x04] = "YCbCr (BT.601)",
        [0x05] = "YCbCr (BT.709)"
    };

    private static readonly IReadOnlyDictionary<ushort, string> OutputSelectValues = new Dictionary<ushort, string>
    {
        [0x01] = "VGA",
        [0x02] = "DVI",
        [0x03] = "HDMI",
        [0x04] = "DisplayPort"
    };

    private static readonly IReadOnlyDictionary<ushort, string> AudioMuteValues = new Dictionary<ushort, string>
    {
        [0x01] = "Muted",
        [0x02] = "Unmuted"
    };

    private static readonly IReadOnlyDictionary<ushort, string> PowerModeValues = new Dictionary<ushort, string>
    {
        [0x01] = "On",
        [0x02] = "Standby",
        [0x03] = "Suspend",
        [0x04] = "Off (DPM)",
        [0x05] = "Hard Power Off"
    };

    private static readonly IReadOnlyDictionary<ushort, string> OsdLockValues = new Dictionary<ushort, string>
    {
        [0x01] = "Locked (Buttons Disabled)",
        [0x02] = "Unlocked (Buttons Enabled)"
    };

    private static readonly IReadOnlyDictionary<ushort, string> OsdLanguageValues = new Dictionary<ushort, string>
    {
        [0x01] = "Chinese (Traditional)",
        [0x02] = "English",
        [0x03] = "French",
        [0x04] = "German",
        [0x05] = "Italian",
        [0x06] = "Japanese",
        [0x07] = "Korean",
        [0x08] = "Portuguese (Portugal)",
        [0x09] = "Russian",
        [0x0A] = "Spanish",
        [0x0B] = "Swedish",
        [0x0C] = "Turkish",
        [0x0D] = "Chinese (Simplified)",
        [0x0E] = "Portuguese (Brazil)",
        [0x12] = "Dutch",
        [0x14] = "Polish"
    };

    private static readonly IReadOnlyDictionary<ushort, string> DisplayTechnologyValues = new Dictionary<ushort, string>
    {
        [0x01] = "CRT (Shadow Mask)",
        [0x02] = "CRT (Aperture Grille)",
        [0x03] = "LCD (Active Matrix)",
        [0x04] = "LCoS",
        [0x05] = "Plasma",
        [0x06] = "OLED",
        [0x07] = "EL",
        [0x08] = "MEM / MicroLED"
    };

    private static readonly HashSet<byte> ResetCodes = [0x04, 0x05, 0x06, 0x08, 0x0A];

    public static IReadOnlyList<byte> FallbackProbeCodes { get; } =
    [
        0x10, // Brightness
        0x12, // Contrast
        0x14, // Color Preset
        0x16, // Red Gain
        0x18, // Green Gain
        0x1A, // Blue Gain
        0x60, // Input Source
        0x62, // Audio Volume
        0x87, // Sharpness
        0x8D, // Audio Mute
        0xDC, // Display Mode
        0xD6  // Power Mode
    ];

    private static readonly Dictionary<byte, VcpFeatureDefinition> Definitions = new()
    {
        // Display
        [0x10] = new(0x10, "Brightness", VcpCategory.Display, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x12] = new(0x12, "Contrast", VcpCategory.Display, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x6B] = new(0x6B, "Backlight Level", VcpCategory.Display, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x87] = new(0x87, "Sharpness", VcpCategory.Display, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x8A] = new(0x8A, "Color Saturation", VcpCategory.Display, VcpControlKind.Continuous, false, null, EmptyValues),
        [0xDC] = new(0xDC, "Display Mode", VcpCategory.Display, VcpControlKind.NonContinuous, false, null, DisplayModeValues, Description: "Picture preset optimized for different tasks."),
        [0x86] = new(0x86, "Display Scaling", VcpCategory.Display, VcpControlKind.NonContinuous, false, null, DisplayScalingValues, Description: "How lower resolutions fill the screen."),
        [0xAA] = new(0xAA, "Screen Orientation", VcpCategory.Display, VcpControlKind.NonContinuous, false, null, ScreenOrientationValues, IsUniversalEnum: true),

        // Color
        [0x14] = new(0x14, "Color Temperature", VcpCategory.Color, VcpControlKind.NonContinuous, false, null, ColorPresetValues, Description: "Warm (yellowish) to cool (bluish) white balance."),
        [0x16] = new(0x16, "Red Gain", VcpCategory.Color, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x18] = new(0x18, "Green Gain", VcpCategory.Color, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x1A] = new(0x1A, "Blue Gain", VcpCategory.Color, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x6C] = new(0x6C, "Red Black Level", VcpCategory.Color, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x6E] = new(0x6E, "Green Black Level", VcpCategory.Color, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x70] = new(0x70, "Blue Black Level", VcpCategory.Color, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x72] = new(0x72, "Gamma", VcpCategory.Color, VcpControlKind.NonContinuous, false, null, EmptyValues, Description: "Mid-tone brightness curve (lower looks lighter, higher deeper)."),
        [0x59] = new(0x59, "6-Axis Saturation: Red", VcpCategory.Color, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x5A] = new(0x5A, "6-Axis Saturation: Yellow", VcpCategory.Color, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x5B] = new(0x5B, "6-Axis Saturation: Green", VcpCategory.Color, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x5C] = new(0x5C, "6-Axis Saturation: Cyan", VcpCategory.Color, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x5D] = new(0x5D, "6-Axis Saturation: Blue", VcpCategory.Color, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x5E] = new(0x5E, "6-Axis Saturation: Magenta", VcpCategory.Color, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x9B] = new(0x9B, "6-Axis Hue: Red", VcpCategory.Color, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x9C] = new(0x9C, "6-Axis Hue: Yellow", VcpCategory.Color, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x9D] = new(0x9D, "6-Axis Hue: Green", VcpCategory.Color, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x9E] = new(0x9E, "6-Axis Hue: Cyan", VcpCategory.Color, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x9F] = new(0x9F, "6-Axis Hue: Blue", VcpCategory.Color, VcpControlKind.Continuous, false, null, EmptyValues),
        [0xA0] = new(0xA0, "6-Axis Hue: Magenta", VcpCategory.Color, VcpControlKind.Continuous, false, null, EmptyValues),

        // Input & Audio
        [0x60] = new(
            0x60,
            "Input Source",
            VcpCategory.InputAudio,
            VcpControlKind.NonContinuous,
            RequiresConfirmation: true,
            ConfirmationMessage: "Switching the input source may immediately blank this PC's screen. Continue?",
            KnownValues: InputSourceValues,
            Description: "Active video port (HDMI, DisplayPort, USB-C)."),
        [0x62] = new(0x62, "Speaker Volume", VcpCategory.InputAudio, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x8D] = new(0x8D, "Audio Mute", VcpCategory.InputAudio, VcpControlKind.NonContinuous, false, null, AudioMuteValues, IsUniversalEnum: true),
        [0xD6] = new(
            0xD6,
            "Power Mode",
            VcpCategory.InputAudio,
            VcpControlKind.NonContinuous,
            RequiresConfirmation: true,
            ConfirmationMessage: "Changing power mode will turn off or put this monitor to sleep. Continue?",
            KnownValues: PowerModeValues,
            IsUniversalEnum: true,
            Description: "Turn monitor on, standby, or power off."),
        [0xCC] = new(0xCC, "On-Screen Menu Language", VcpCategory.InputAudio, VcpControlKind.NonContinuous, false, null, OsdLanguageValues),
        [0xCA] = new(
            0xCA,
            "Monitor Buttons (OSD Lock)",
            VcpCategory.InputAudio,
            VcpControlKind.NonContinuous,
            false,
            null,
            OsdLockValues,
            IsUniversalEnum: true,
            Description: "Lock or unlock the physical buttons on your monitor."),
        [0x04] = new(
            0x04,
            "Restore Factory Defaults",
            VcpCategory.InputAudio,
            VcpControlKind.WriteOnly,
            RequiresConfirmation: true,
            ConfirmationMessage: "Restore all monitor hardware settings to factory defaults?",
            KnownValues: EmptyValues,
            Description: "Resets every monitor setting back to factory state."),
        [0x05] = new(
            0x05,
            "Restore Brightness & Contrast",
            VcpCategory.InputAudio,
            VcpControlKind.WriteOnly,
            RequiresConfirmation: true,
            ConfirmationMessage: "Restore monitor brightness and contrast to factory defaults?",
            KnownValues: EmptyValues),
        [0x06] = new(
            0x06,
            "Restore Geometry Defaults",
            VcpCategory.InputAudio,
            VcpControlKind.WriteOnly,
            RequiresConfirmation: true,
            ConfirmationMessage: "Restore monitor geometry settings to factory defaults?",
            KnownValues: EmptyValues),
        [0x08] = new(
            0x08,
            "Restore Color Defaults",
            VcpCategory.InputAudio,
            VcpControlKind.WriteOnly,
            RequiresConfirmation: true,
            ConfirmationMessage: "Restore monitor color settings to factory defaults?",
            KnownValues: EmptyValues),
        [0x0A] = new(
            0x0A,
            "Restore TV Defaults",
            VcpCategory.InputAudio,
            VcpControlKind.WriteOnly,
            RequiresConfirmation: true,
            ConfirmationMessage: "Restore monitor TV defaults?",
            KnownValues: EmptyValues),

        // Read-only telemetry & internal DDC/CI protocol registers (filtered out of interactive user controls)
        [0x02] = new(0x02, "New Control Value", VcpCategory.Advanced, VcpControlKind.NonContinuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0x0B] = new(0x0B, "Color Temperature Increment", VcpCategory.Advanced, VcpControlKind.Continuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0x0C] = new(0x0C, "Color Temperature Request", VcpCategory.Advanced, VcpControlKind.Continuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0x1E] = new(0x1E, "Auto Setup", VcpCategory.Display, VcpControlKind.WriteOnly, false, null, EmptyValues),
        [0x20] = new(0x20, "Horizontal Position", VcpCategory.Display, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x30] = new(0x30, "Vertical Position", VcpCategory.Display, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x52] = new(0x52, "Active Control", VcpCategory.Advanced, VcpControlKind.NonContinuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0x64] = new(0x64, "Audio Treble", VcpCategory.InputAudio, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x66] = new(0x66, "Audio Bass", VcpCategory.InputAudio, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x68] = new(0x68, "Audio Balance", VcpCategory.InputAudio, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x8F] = new(0x8F, "Audio Treble", VcpCategory.InputAudio, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x91] = new(0x91, "Audio Bass", VcpCategory.InputAudio, VcpControlKind.Continuous, false, null, EmptyValues),
        [0x93] = new(0x93, "Audio Balance", VcpCategory.InputAudio, VcpControlKind.Continuous, false, null, EmptyValues),
        [0xAC] = new(0xAC, "Horizontal Frequency", VcpCategory.Advanced, VcpControlKind.Continuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0xAE] = new(0xAE, "Vertical Frequency", VcpCategory.Advanced, VcpControlKind.Continuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0xB0] = new(0xB0, "Settings Store/Restore", VcpCategory.Advanced, VcpControlKind.NonContinuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0xB2] = new(0xB2, "Sub-Pixel Layout", VcpCategory.Advanced, VcpControlKind.NonContinuous, false, null, SubPixelLayoutValues, IsProtocolInternal: true),
        [0xB4] = new(0xB4, "Source Timing Mode", VcpCategory.Advanced, VcpControlKind.NonContinuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0xB5] = new(0xB5, "Source Color Coding", VcpCategory.Advanced, VcpControlKind.NonContinuous, false, null, SourceColorCodingValues, IsProtocolInternal: true),
        [0xB6] = new(0xB6, "Display Technology", VcpCategory.Advanced, VcpControlKind.NonContinuous, false, null, DisplayTechnologyValues, IsProtocolInternal: true),
        [0xC0] = new(0xC0, "Display Usage Time", VcpCategory.Advanced, VcpControlKind.Continuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0xC2] = new(0xC2, "Display Descriptor Length", VcpCategory.Advanced, VcpControlKind.Continuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0xC4] = new(0xC4, "Enable Display Descriptor", VcpCategory.Advanced, VcpControlKind.NonContinuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0xC6] = new(0xC6, "Application Enable Key", VcpCategory.Advanced, VcpControlKind.NonContinuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0xC8] = new(0xC8, "Display Controller Type", VcpCategory.Advanced, VcpControlKind.NonContinuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0xC9] = new(0xC9, "Display Firmware Level", VcpCategory.Advanced, VcpControlKind.Continuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0xCD] = new(0xCD, "Status Indicators", VcpCategory.Advanced, VcpControlKind.NonContinuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0xCE] = new(0xCE, "Auxiliary Display Size", VcpCategory.Advanced, VcpControlKind.Continuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0xCF] = new(0xCF, "Auxiliary Display Data", VcpCategory.Advanced, VcpControlKind.NonContinuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0xD0] = new(0xD0, "Output Select", VcpCategory.InputAudio, VcpControlKind.NonContinuous, false, null, OutputSelectValues),
        [0xD2] = new(0xD2, "Asset Tag", VcpCategory.Advanced, VcpControlKind.NonContinuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0xD4] = new(0xD4, "Stereo Video Mode", VcpCategory.Display, VcpControlKind.NonContinuous, false, null, StereoVideoValues),
        [0xDA] = new(0xDA, "Scan Mode", VcpCategory.Display, VcpControlKind.NonContinuous, false, null, ScanModeValues, IsUniversalEnum: true),
        [0xDB] = new(0xDB, "Image Mode", VcpCategory.Display, VcpControlKind.NonContinuous, false, null, ImageModeValues),
        [0xDE] = new(0xDE, "Scratch Pad", VcpCategory.Advanced, VcpControlKind.Continuous, false, null, EmptyValues, IsProtocolInternal: true),
        [0xDF] = new(0xDF, "VCP Version", VcpCategory.Advanced, VcpControlKind.NonContinuous, false, null, EmptyValues, IsProtocolInternal: true)
    };

    public static bool IsKnownStandardCode(byte code) => Definitions.ContainsKey(code);

    public static VcpFeatureDefinition GetDefinition(byte code)
    {
        if (Definitions.TryGetValue(code, out var def))
        {
            return def;
        }

        return new VcpFeatureDefinition(
            Code: code,
            Name: $"Custom Setting #{code}",
            Category: VcpCategory.Advanced,
            ControlKind: VcpControlKind.Continuous,
            RequiresConfirmation: false,
            ConfirmationMessage: null,
            KnownValues: EmptyValues);
    }

    public static string FormatOptionLabel(byte code, ushort value)
    {
        if (code == 0x72)
        {
            return FormatGammaLabel(value);
        }

        if (Definitions.TryGetValue(code, out var def)
            && def.KnownValues.TryGetValue(value, out var knownLabel))
        {
            return knownLabel;
        }

        return $"Preset {value}";
    }

    private static string FormatGammaLabel(ushort value)
    {
        if (value == 0)
        {
            return "Default";
        }

        // 16-bit MCCS Gamma (SH << 8 | SL): SH encodes (gamma - 1.00) * 100
        if (value >= 0x3200)
        {
            var sh = value >> 8;
            var gamma = 1.0 + (sh / 100.0);
            return string.Create(CultureInfo.InvariantCulture, $"Gamma {gamma:0.0#}");
        }

        // Single-byte MCCS Gamma encoding (e.g. 0x50 = 1.8, 0x64 = 2.0, 0x78 = 2.2, 0x8C = 2.4)
        if (value is >= 0x32 and <= 0xFA)
        {
            var gamma = 1.0 + (value / 100.0);
            return string.Create(CultureInfo.InvariantCulture, $"Gamma {gamma:0.0#}");
        }

        return $"Gamma Preset {value}";
    }

    public static bool RequiresConfirmationForValue(byte code, ushort targetValue)
    {
        if (code == 0x60 || ResetCodes.Contains(code))
        {
            return true;
        }

        if (code == 0xD6)
        {
            return targetValue != 0x01;
        }

        return false;
    }

    public static string GetConfirmationMessage(byte code, ushort targetValue)
    {
        var def = GetDefinition(code);
        if (!string.IsNullOrWhiteSpace(def.ConfirmationMessage))
        {
            return def.ConfirmationMessage;
        }

        return $"Send value 0x{targetValue:X2} to {def.Name} (0x{code:X2})?";
    }
}
