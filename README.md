<p align="center">
  <img src="assets/deskosd-icon.png" width="128" height="128" alt="DeskOSD Icon" />
</p>

<h1 align="center">DeskOSD</h1>

<p align="center">
  <strong>Control every hardware setting on your monitor from a tiny Windows UI — no bezel buttons required.</strong>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-222222?style=flat-square&logo=windows" alt="Windows 10 / 11" />
  <img src="https://img.shields.io/badge/.NET-9.0%20WPF-444444?style=flat-square&logo=dotnet" alt=".NET 9 WPF" />
  <img src="https://img.shields.io/badge/Protocol-DDC%2FCI%20(MCCS)-666666?style=flat-square" alt="DDC/CI MCCS" />
</p>

---

## Overview

Adjusting desktop monitor hardware settings usually means reaching behind the bezel and clicking through slow on-screen display (OSD) menus. **DeskOSD** talks directly to your monitor hardware over **DDC/CI** (`dxva2.dll`) from a compact, native Windows 11 Fluent desktop window.

It queries each display's MCCS capabilities string at launch, builds clean controls for every standard feature your monitor supports, and exposes manufacturer-specific and raw VCP codes under an **Advanced** tab.

## Features

- **Dynamic Hardware Discovery** — Automatically parses each monitor's DDC/CI capabilities string and organizes supported controls into **Display**, **Color**, **Input & Audio**, and **Advanced** tabs.
- **Extensible Monitor Profile Database** — Ships with an embedded [monitor-profiles.json](src/DeskOSD.Core/Data/monitor-profiles.json) database to map brand-specific OSD preset names accurately, plus optional local overrides at `%LocalAppData%\DeskOSD\monitor-profiles.json`.
- **Developer Tools (Raw VCP)** — Includes a collapsible **Developer Tools** panel in **Advanced** to read/write any hex VCP code directly and inspect raw capabilities strings.
- **Resilient Fallback Mode** — If a monitor fails to return a capabilities string, DeskOSD safely probes common standard VCP codes without fabricating unverified input ports or modes.
- **Multi-Monitor Ready** — Resolves friendly EDID display names via Windows `QueryDisplayConfig`, disambiguates identical dual monitors (`#1`, `#2`), and refreshes automatically on display hotplug.
- **Hybrid Window & Optional System Tray** — Runs as a compact standalone window (`380 × 540`) with a toggleable **Keep in System Tray** option (**off by default**). When off, closing exits completely and leaves no tray icon behind.
- **Native Windows 11 Fluent Look** — Follows your Windows Light/Dark theme automatically with low memory usage and single-instance window activation.
- **Built-in Hardware Safeguards**
  - Serialized per-monitor async I²C command queues with slider debouncing and coalescing to avoid locking up monitor firmware.
  - Confirmation prompts before disruptive commands (**Input Source** switch, non-On **Power Mode**, and **Restore Defaults**).
  - Explicit **Save to Monitor** (`SaveCurrentSettings`) button in **Advanced** — never called automatically, preventing unnecessary monitor EEPROM wear.

## Requirements

- Windows 10 or Windows 11 (x64)
- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) (to build from source)
- External monitor with **DDC/CI enabled** in its on-screen menu

> **Note:** Built-in laptop panels (eDP) typically do not expose DDC/CI, and some proprietary vendor OSD features (such as manufacturer USB-only gaming tools) are not exposed over DDC/CI by monitor firmware.

## Getting Started

```powershell
# Clone the repository
git clone https://github.com/overflowd/DeskOSD.git
cd DeskOSD

# Build in Release mode
dotnet build DeskOSD.sln -c Release

# Run the unit test suite
dotnet test DeskOSD.sln -c Release

# Launch DeskOSD
dotnet run --project src/DeskOSD.App/DeskOSD.App.csproj -c Release
```

### Publish Single-File Executable

```powershell
dotnet publish src/DeskOSD.App/DeskOSD.App.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
```

## Architecture

```text
DeskOSD.sln
├── assets/
│   └── deskosd-icon.png         # App icon asset
├── src/
│   ├── DeskOSD.Core/            # Win32 dxva2/user32 P/Invoke, MCCS parser & catalog, monitor profiles, serialized I2C queue, JSON settings
│   └── DeskOSD.App/             # .NET 9 WPF Fluent UI, MVVM ViewModels, optional tray & single-instance services
└── tests/
    └── DeskOSD.Core.Tests/      # Headless xUnit test suite covering Core and App ViewModels
```

Settings are stored locally at `%LocalAppData%\DeskOSD\settings.json`.

## Testing

`tests/DeskOSD.Core.Tests` contains a headless xUnit test suite that runs without physical DDC/CI hardware by mocking the Win32 hardware seam (`IDdcBackend` / `IMonitorService`):

- **MCCS Capabilities & Catalog (`MccsCapabilitiesParserTests`, `MccsCatalogTests`):** Fault-tolerant parsing (truncated, unbalanced, mixed-case capability strings), standard VCP definitions, confirmation guards, and label formatting.
- **Monitor Profile Database (`MonitorProfileDatabaseTests`):** Built-in brand/model matching, specificity precedence, and user JSON override/corrupt-file fallback.
- **DDC/CI Command Queue & Service (`MonitorCommandQueueTests`, `DdcMonitorServiceTests`):** Strict per-monitor serialization, coalesced slider writes, transient retries, handle disposal, duplicate-monitor disambiguation, Gamma header cleanup, and fallback probing rules.
- **Settings & Input Parsing (`JsonSettingsStoreTests`, `HexParserTests`):** Atomic JSON settings persistence, corrupt-file recovery, and hex/decimal input parsing.
- **ViewModels (`VcpFeatureViewModelTests`, `MainViewModelTests`):** Debounced slider flushes, stale write protection, confirmation cancellation reverts, RGB Gain dependency locking, tray toggle persistence, and overlapping refresh handling.

Run all tests with:

```powershell
dotnet test DeskOSD.sln -c Release
```

## Roadmap

- Saved hardware profiles / presets (e.g., Night, Work, Gaming)
- Global keyboard shortcuts
