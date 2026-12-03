using System.IO;
using DeskOSD.Core.Mccs;

namespace DeskOSD.Core.Tests;

public sealed class MonitorProfileDatabaseTests
{
    [Fact]
    public void DefaultDatabase_MatchesLenovoLegionR27qeColorPresets()
    {
        var db = MonitorProfileDatabase.LoadDefault(userOverridePath: null);

        Assert.True(db.TryResolveOptionLabel("Lenovo Legion R27qe", "R27qe", 0x14, 0x01, out var srgb));
        Assert.Equal("sRGB", srgb);

        Assert.True(db.TryResolveOptionLabel("Lenovo Legion R27qe", "R27qe", 0x14, 0x05, out var warm));
        Assert.Equal("Warm", warm);

        Assert.True(db.TryResolveOptionLabel("Lenovo Legion R27qe", "R27qe", 0x14, 0x06, out var neutral));
        Assert.Equal("Neutral", neutral);

        Assert.True(db.TryResolveOptionLabel("Lenovo Legion R27qe", "R27qe", 0x14, 0x08, out var cool));
        Assert.Equal("Cool", cool);

        Assert.True(db.TryResolveOptionLabel("Lenovo Legion R27qe", "R27qe", 0x14, 0x0B, out var user));
        Assert.Equal("User", user);

        Assert.True(db.TryResolveOptionLabel("Lenovo Legion R27qe", "R27qe", 0x14, 0x0F, out var dci));
        Assert.Equal("DCI-P3", dci);
    }

    [Fact]
    public void TryResolveOptionLabel_MoreSpecificMatchWinsOverGenericBrand()
    {
        const string json = """
        {
          "profiles": [
            {
              "name": "Generic Brand",
              "match": ["BrandX"],
              "vcpOptions": { "14": { "0F": "Generic Mode" } }
            },
            {
              "name": "BrandX Pro 27",
              "match": ["BrandX Pro 27"],
              "vcpOptions": { "14": { "0F": "DCI-P3 Cinema" } }
            }
          ]
        }
        """;

        var db = MonitorProfileDatabase.FromJson(json);

        Assert.True(db.TryResolveOptionLabel("BrandX Pro 27", "BrandX Pro 27", 0x14, 0x0F, out var label));
        Assert.Equal("DCI-P3 Cinema", label);
    }

    [Fact]
    public void UserOverrideFile_OverridesEmbeddedProfileAndIgnoresCorruptJson()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"deskosd-prof-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, """
            {
              "profiles": [
                {
                  "name": "Custom R27qe",
                  "match": ["R27qe"],
                  "vcpOptions": { "14": { "0F": "My Cinema Mode" } }
                }
              ]
            }
            """);

            var db = MonitorProfileDatabase.LoadDefault(tempFile);
            Assert.True(db.TryResolveOptionLabel("Lenovo Legion R27qe", "R27qe", 0x14, 0x0F, out var label));
            Assert.Equal("My Cinema Mode", label);

            // Corrupt override file must safely fall back to embedded database
            File.WriteAllText(tempFile, "{ corrupt json");
            var fallbackDb = MonitorProfileDatabase.LoadDefault(tempFile);
            Assert.True(fallbackDb.TryResolveOptionLabel("Lenovo Legion R27qe", "R27qe", 0x14, 0x0F, out var embeddedLabel));
            Assert.Equal("DCI-P3", embeddedLabel);
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }
}
