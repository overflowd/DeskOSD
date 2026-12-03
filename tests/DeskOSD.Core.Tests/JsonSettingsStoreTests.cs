using System.IO;
using DeskOSD.Core.Models;
using DeskOSD.Core.Services;

namespace DeskOSD.Core.Tests;

public sealed class JsonSettingsStoreTests : IDisposable
{
    private readonly string _tempDir;

    public JsonSettingsStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "DeskOSD.Tests." + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void Load_WhenFileMissing_ReturnsDefaultsWithTrayDisabled()
    {
        var path = Path.Combine(_tempDir, "settings.json");
        var store = new JsonSettingsStore(path);

        var settings = store.Load();

        Assert.False(settings.KeepInSystemTray);
    }

    [Fact]
    public void SaveAndLoad_RoundTripsKeepInSystemTrayTrue()
    {
        var path = Path.Combine(_tempDir, "settings.json");
        var store = new JsonSettingsStore(path);

        store.Save(new AppSettings(KeepInSystemTray: true));
        var loaded = store.Load();

        Assert.True(loaded.KeepInSystemTray);
    }

    [Fact]
    public void Load_WhenJsonCorrupt_FallsBackToDefaults()
    {
        var path = Path.Combine(_tempDir, "settings.json");
        File.WriteAllText(path, "{ invalid json");
        var store = new JsonSettingsStore(path);

        var settings = store.Load();

        Assert.False(settings.KeepInSystemTray);
    }

    [Fact]
    public void Save_CreatesMissingParentDirectory()
    {
        var path = Path.Combine(_tempDir, "nested", "dir", "settings.json");
        var store = new JsonSettingsStore(path);

        store.Save(new AppSettings(KeepInSystemTray: true));

        Assert.True(File.Exists(path));
        Assert.True(store.Load().KeepInSystemTray);
    }
}
