# DeskOSD

**DeskOSD** is a lightweight, native Windows desktop utility for controlling your connected monitors' hardware settings directly over **DDC/CI** — without reaching for physical OSD buttons.

## Features

- **Full Hardware Control over DDC/CI:** Automatically queries each monitor's MCCS capabilities string and exposes all supported settings across clean categories (`Display`, `Color`, `Input & Audio`, and `Advanced`).
- **Vendor & Undocumented VCP Support:** Surfaces manufacturer-specific VCP codes reported by your monitor, plus a **Manual VCP Command** panel to read/write any hex VCP code directly.
- **Resilient Fallback Mode:** If a monitor does not return a capabilities string, DeskOSD safely probes standard VCP codes without fabricating unverified input ports or modes.
- **Multi-Monitor Support:** Detects all connected displays with friendly EDID names (automatically disambiguating identical monitor models) and refreshes on display topology changes.
- **Hybrid Window & Optional System Tray:** Opens as a compact standalone window (`380 × 540`) with an optional **Keep in System Tray** toggle (**off by default**). When off, closing exits completely with no tray icon.
- **Native Windows 11 Fluent Theme:** Automatically follows your Windows Light/Dark theme with a low memory footprint.
- **Hardware Safety Guards:**
  - Serialized per-monitor DDC/CI command queues with slider debouncing/coalescing to avoid freezing monitor OSD firmware.
  - Confirmation prompts before disruptive actions (`Input Source` switch, non-On `Power Mode`, and `Restore Defaults`).
  - Explicit **Save to Monitor** button (`SaveCurrentSettings`) in `Advanced` — never auto-called, avoiding unnecessary monitor EEPROM wear.

## Requirements

- Windows 10 or Windows 11 (x64)
- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) (for building from source)
- External monitor with **DDC/CI enabled** in its on-screen menu (note: built-in laptop panels typically do not expose DDC/CI)

## Build & Run

```powershell
# Build solution
dotnet build DeskOSD.sln -c Release

# Run unit tests
dotnet test DeskOSD.sln -c Release

# Launch DeskOSD
dotnet run --project src/DeskOSD.App/DeskOSD.App.csproj -c Release
```

### Publish Single-File Executable

```powershell
dotnet publish src/DeskOSD.App/DeskOSD.App.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
```

## Architecture

- `src/DeskOSD.Core` — Win32 `dxva2.dll` / `user32.dll` P/Invoke backend, fault-tolerant MCCS capabilities parser, MCCS 2.2a catalog, per-monitor serialized async command queue, fallback probing, and JSON settings persistence (`%LocalAppData%\DeskOSD\settings.json`).
- `src/DeskOSD.App` — `.NET 9` WPF Fluent UI, MVVM ViewModels, optional WinForms system tray integration, and single-instance activation.
- `tests/DeskOSD.Core.Tests` — Headless xUnit test suite covering parsing, catalog mapping, queue serialization/coalescing/retries, DDC service orchestration, fallback rules, settings persistence, and ViewModels.

## Roadmap

- Saved profiles / presets (e.g., Night, Gaming, Work)
- Global keyboard shortcuts
