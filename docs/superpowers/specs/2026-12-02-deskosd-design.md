# DeskOSD — Design Document

**Date:** 2026-12-02  
**Status:** Approved

---

## 1. Intent & Why

Adjusting a desktop monitor's hardware settings normally requires reaching behind or under the bezel, pressing physical OSD buttons, and stepping through sluggish on-screen menus. **DeskOSD** replaces that workflow with a compact, native Windows desktop utility that controls all hardware settings a connected monitor exposes over **DDC/CI** (Display Data Channel / Command Interface).

Everything in the product — UI labels, VCP feature names, tooltips, error messages, code, documentation, and GitHub README — is written in **English**.

---

## 2. Goals, Non-Goals, and Anti-Goals

### Goals
- **Full hardware setting access:** Automatically discover every VCP (Virtual Control Panel) capability each connected monitor exposes via DDC/CI, presenting standard settings in clean, human-readable categories and surfacing every remaining/vendor-specific code in an `Advanced` tab (plus a manual raw VCP Read/Write tool for undocumented codes).
- **Compact, native Windows UI:** A small, unobtrusive desktop window (~380×540 px) using Windows 11 Fluent styling that automatically matches the system Light/Dark theme.
- **Hybrid window & optional tray mode:** Works as a normal standalone desktop window by default. Includes a toggleable **Keep in System Tray** setting (**off by default**). When off, closing the window exits the app cleanly and no tray icon is shown. When on, a tray icon is shown, closing hides the window to the tray, and clicking the tray icon restores it.
- **Multi-monitor support:** Automatically detect all connected monitors and let the user switch between them from the top bar.
- **Clean extensibility:** Keep the DDC/CI hardware backend decoupled from the WPF UI so future versions can cleanly add profiles/presets and global keyboard shortcuts without reworking hardware communication.

### Non-Goals (v1)
- **Saved profiles / presets** (e.g., Night, Gaming, Work) — explicitly deferred to a future version.
- **Global keyboard shortcuts / hotkeys** — explicitly deferred to a future version.
- **Cross-platform support** (macOS / Linux) — Windows only.
- **Vendor proprietary USB-HID control protocols** (e.g., Dell/LG/MSI USB upstream apps) or software gamma-ramp overlays — strictly real monitor hardware settings over DDC/CI.
- **Launch at Windows startup** — omitted from v1 to stay minimal.

### Anti-Goals (Failure Conditions)
- **UI freezes:** DDC/CI I²C reads/writes take 40–100 ms each and capability queries can take 1–3 seconds. Blocking the UI thread during any DDC/CI call is unacceptable.
- **Flooding the monitor:** Sending raw `SetVCPFeature` calls on every pixel of slider movement causes monitor lag, dropped commands, or frozen OSD firmware. Slider writes must be coalesced/debounced and serialized per monitor.
- **Silent failure on unsupported displays:** Laptop internal panels (eDP) or monitors with DDC/CI disabled must never crash or show a mysterious blank window; they must show a clear, actionable status message.
- **Accidental blackouts:** One accidental click on Power Off, Factory Reset, or Input Source switch must not silently blank the user's screen without confirmation.

---

## 3. Technical Constraints & Hardware Realities

- **Target OS & Runtime:** Windows 10 / 11 (x64), `.NET 9` (`net9.0-windows`).
- **Hardware protocol:** Windows Display Configuration (`user32.dll` `EnumDisplayMonitors`, `QueryDisplayConfig`, `DisplayConfigGetDeviceInfo`) for reliable friendly monitor names without WMI dependencies, paired with Windows Monitor Configuration API (`dxva2.dll`: `GetNumberOfPhysicalMonitorsFromHMONITOR`, `GetPhysicalMonitorsFromHMONITOR`, `DestroyPhysicalMonitors`, `GetCapabilitiesStringLength`, `CapabilitiesRequestAndCapabilitiesReply`, `GetVCPFeatureAndVCPFeatureReply`, `SetVCPFeature`, `SaveCurrentSettings`).
- **Handle lifecycle:** Every `PHYSICAL_MONITOR` handle array obtained from `dxva2.dll` must be released with `DestroyPhysicalMonitors` on refresh, monitor topology change, and application shutdown.
- **Serialized I²C access:** DDC/CI commands to the same physical monitor must never execute concurrently. Each monitor uses a serialized asynchronous command queue with brief inter-command pacing (~40–50 ms) and automatic retry (1–2 retries) on transient I²C/checksum errors.
- **Malformed or missing capabilities strings:** Real-world monitors frequently return slightly malformed MCCS capability strings (inconsistent casing, extra spaces, missing outer parentheses, unknown vendor codes) or fail the capabilities query entirely while still supporting direct VCP get/set.
  - The parser must be fault-tolerant.
  - If `CapabilitiesRequestAndCapabilitiesReply` fails or yields no VCP entries, fall back to probing a safe set of common standard VCP codes (`0x10` Brightness, `0x12` Contrast, `0x14` Color Preset, `0x16`/`0x18`/`0x1A` RGB Gain, `0x60` Input Source, `0x62` Audio Volume, `0x87` Sharpness, `0x8D` Audio Mute, `0xDC` Display Mode, `0xD6` Power Mode) so standard controls still work whenever the monitor accepts VCP commands, while keeping the manual Raw VCP Read/Write tool available.
  - **Fallback discrete-value handling (design call):** Because `GetVCPFeatureAndVCPFeatureReply` returns `(current, max, type)` without enumerating supported discrete options, fallback mode treats probed discrete codes safely:
    - Continuous codes (`0x10`, `0x12`, `0x16`, `0x18`, `0x1A`, `0x62`, `0x87`) render as normal sliders using the reported `max` value.
    - Universal fixed-enum codes (`0x8D` Audio Mute, `0xD6` Power Mode) render as standard dropdowns using their universal MCCS values.
    - Monitor-dependent discrete codes (`0x14` Color Preset, `0x60` Input Source, `0xDC` Display Mode) render as a current-value readout (displaying the MCCS label if recognized) with a numeric/hex value input + `Apply` button rather than fabricating unverified dropdown options (retaining the confirmation dialog for `0x60`).
- **Persisting settings to monitor NVRAM (`SaveCurrentSettings`, design call):** Most modern monitors persist `SetVCPFeature` writes automatically, while calling `SaveCurrentSettings` repeatedly can cause OSD glitches and EEPROM wear. Therefore, the app **never** calls `SaveCurrentSettings` automatically; instead, `IMonitorService` exposes `SaveCurrentSettingsAsync(monitorId)` wired to an explicit **`Save to Monitor`** action button in the `Advanced` tab (with non-blocking confirmation/status feedback) for older monitors that only hold DDC changes in volatile RAM.
- **Single-instance behavior:** Launching the executable while an instance is already running (especially when hidden in the tray) must signal the running instance to show and focus its window, then exit the second process.

---

## 4. Approaches Considered & Selected

Three implementation approaches were evaluated against the user's goals and installed tooling (`.NET 9 SDK` and `Node.js v22` installed):

1. **C# + WPF (.NET 9) — Selected**
   - *How:* Direct P/Invoke into `dxva2.dll` and `user32.dll` with zero external drivers; .NET 9 WPF built-in Windows 11 Fluent theme (`ThemeMode="System"`); native system tray support.
   - *Tradeoffs:* Lightweight (~25–40 MB RAM), instant launch, single-file publishable, SDK already installed, clean path for future hotkeys/profiles. Windows-only, which aligns with our target.
2. **C# (.NET 9) Backend + WebView2 (HTML/CSS/JS UI)**
   - *How:* C# handles DDC/CI and window/tray lifecycle; UI renders in Windows' built-in Edge WebView2.
   - *Tradeoffs:* Maximum CSS/HTML design freedom, but adds a WebView2 process (~60–90 MB RAM) and a C#↔JS messaging bridge for a small utility.
3. **Electron (Node.js v22 + native DDC bridge)**
   - *How:* Web desktop shell with a native Windows addon calling `dxva2.dll`.
   - *Tradeoffs:* Theoretically cross-platform, but contradicts the "tiny UI" goal due to 100+ MB distribution size, high memory footprint, and native Windows C++ build friction.

---

## 5. UI & Interaction Design

### Window Layout
```text
┌───────────────────────────────────────┐
│ [ DELL U2723QE ▾ ]         [↻]  [⚙]  │  <- Monitor selector, Refresh, Settings
├───────────────────────────────────────┤
│ [Display] [Color] [Input/Audio] [Adv] │  <- Dynamic category tabs
├───────────────────────────────────────┤
│ Brightness                        75  │
│ ───────────────●─────                 │
│                                       │
│ Contrast                          50  │
│ ──────────●──────────                 │
│                                       │
│ Sharpness                         50  │
│ ──────────●──────────                 │
│                                       │
│ Display Mode       [ Standard     ▾ ] │
└───────────────────────────────────────┘
```

- **Dimensions & Chrome:** Default size `380 × 540` px (minimum `340 × 420` px), resizable, scrollable content pane, native Windows 11 Fluent styling (`ThemeMode="System"`).
- **Top Bar:**
  - **Monitor Selector:** Dropdown showing friendly monitor names (disambiguated with `#1`, `#2` if identical models are attached). Displays a clean non-interactive title if only one monitor is connected.
  - **Refresh (`↻`):** Re-enumerates connected displays and reloads capabilities and current VCP values for the active monitor.
  - **Settings (`⚙`):** Toggles a compact settings flyout/panel.
- **Category Tabs:**
  - Tabs for `Display`, `Color`, and `Input & Audio` appear dynamically when the selected monitor supports at least one VCP code in that category.
  - **`Display`:** Brightness (`0x10`), Contrast (`0x12`), Backlight (`0x6B`), Sharpness (`0x87`), Display Mode (`0xDC`), Color Saturation (`0x8A`), Active Control / other image geometry controls reported by the monitor.
  - **`Color`:** Color Preset / Temperature (`0x14`), RGB Video Gain (`0x16`, `0x18`, `0x1A`), RGB Black Level (`0x6C`, `0x6E`, `0x70`), Gamma (`0x72`), Six-Axis Hue/Saturation.
  - **`Input & Audio`:** Input Source (`0x60`), Speaker Volume (`0x62`), Audio Mute (`0x8D`), Power Mode (`0xD6`), OSD Language (`0xCC`), OSD Lock (`0xCA`), Restore Defaults (`0x04`, `0x05`, `0x06`, `0x08`, `0x0A`).
  - **`Advanced` (always visible for any selected monitor):**
    1. **Discovered Features:** Every additional VCP code reported by the monitor's capabilities string not already placed in the first three tabs — labeled with its MCCS 2.2a name when known, or `Vendor Feature (0xXX)` when manufacturer-specific. Each entry displays its current value and provides a slider (continuous), dropdown (if discrete values were listed in capabilities), or numeric input + Apply button.
    2. **Manual VCP Command:** Hex VCP code input (e.g., `10` or `0x10`) with `Read` (shows current value, max value, and type) and `Write` (sends entered value) controls — allowing access even to undocumented codes omitted from the monitor's capabilities string.
    3. **Save to Monitor (`SaveCurrentSettings`):** Explicit action button that persists the monitor's current volatile DDC/CI settings to its internal NVRAM (never invoked automatically, to avoid EEPROM wear and OSD pauses).
    4. **Diagnostics (Collapsible):** Monitor model/MCCS version, DDC/CI status, and the raw capabilities string with a Copy button.
- **Controls & Live Feedback:**
  - **Continuous features:** Slider + live numeric readout; writes are debounced (~60–80 ms) while dragging, and the final value is guaranteed to flush on release. Value input can also be nudged via keyboard arrows.
  - **Discrete features (Non-Continuous):** Dropdown populated with human-readable labels for the monitor's advertised values (e.g., `HDMI-1 (0x11)`, `DisplayPort-1 (0x0F)`), falling back to `Option 0xXX` for unrecognized vendor values.
  - **Write-Only / Action features:** Compact action button (e.g., `Restore Brightness & Contrast`).
- **Safety Confirmations:**
  - Require explicit user confirmation before sending:
    - `Power Mode` (`0xD6`) changes to non-On states (Standby, Suspend, Off).
    - `Input Source` (`0x60`) changes (switching inputs blanks the current PC's view).
    - Any `Restore Defaults` / Factory Reset VCP (`0x04`, `0x05`, `0x06`, `0x08`, `0x0A`).
- **Loading & Error States:**
  - Window opens immediately; monitor capability discovery runs asynchronously with a subtle progress bar.
  - If a monitor fails DDC/CI communication (e.g., DDC/CI disabled in OSD or internal laptop display), display an inline banner explaining how to enable DDC/CI in the monitor's OSD menu alongside a `Retry` button, while keeping the Manual VCP section accessible if the user wants to test a code manually.
  - If a single VCP write fails transiently, show a non-blocking status message at the bottom and revert the control to its last confirmed value.
- **Settings Panel (`⚙`) & Hybrid Tray Behavior:**
  - Setting: **Keep in System Tray** toggle switch (default: **OFF**).
  - Stored in `%LocalAppData%\DeskOSD\settings.json`.
  - Toggling **ON** immediately shows the tray icon; clicking the window's Close (`×`) button hides the window to the tray instead of exiting.
  - Toggling **OFF** immediately removes the tray icon; clicking Close (`×`) exits the application completely.
  - Tray icon interactions (when enabled): Left-click toggles window visibility (show & bring to front / hide); Right-click opens a minimal menu (`Open DeskOSD`, `Exit`).
- **Display Topology Changes:**
  - Listen for Windows display configuration changes (`WM_DISPLAYCHANGE` / `SystemEvents.DisplaySettingsChanged`) and trigger a debounced refresh of the monitor list when displays are connected or disconnected.

---

## 6. Architecture & Solution Structure

```text
DeskOSD.sln
├── src/
│   ├── DeskOSD.Core/                  # Hardware-independent logic + Win32 DDC/CI backend
│   │   ├── Native/                    # dxva2.dll & user32.dll P/Invoke wrappers + SafeHandles
│   │   ├── Mccs/                      # Capabilities parser + MCCS 2.2a VCP metadata catalog
│   │   ├── Models/                    # MonitorInfo, VcpFeature, VcpCapability, AppSettings
│   │   └── Services/                  # IMonitorService, DdcMonitorService, MonitorCommandQueue, JsonSettingsStore
│   └── DeskOSD.App/                   # WPF (.NET 9) UI + Tray + Single-instance host
│       ├── ViewModels/                # MainViewModel, MonitorViewModel, VcpFeatureViewModel, RawVcpViewModel
│       ├── Views/                     # MainWindow, Feature templates, Settings flyout
│       └── Services/                  # TrayService, SingleInstanceService, DialogService
└── tests/
    └── DeskOSD.Core.Tests/            # xUnit tests (parser, MCCS catalog, queue/retry, fallback, settings, VMs)
```

### Key Architectural Guarantees
- `DeskOSD.Core` exposes `IMonitorService` so the entire UI layer and all parsing/queue/retry/fallback logic can be unit-tested headlessly without requiring physical DDC/CI hardware.
- Each monitor gets its own `MonitorCommandQueue` (single-consumer async queue with pacing, cancellation/coalescing for slider writes, and retry policy) to guarantee safe I²C communication.
- Future additions (profiles/presets, global hotkeys) will only need to consume `IMonitorService` (batch-applying VCP maps) without modifying the DDC/CI or MCCS layers.

---

## 7. Decisions Made & What Is Left to the Builder

### Decisions Recorded From User & Design Proposals
- **Application Name (user):** `DeskOSD`.
- **Language (user):** English everywhere (UI, metadata, README, docs).
- **Platform & Stack (user):** Windows-only, C# + WPF on `.NET 9`.
- **Scope (user):** v1 focuses solely on live hardware settings control; profiles and global hotkeys deferred to future versions.
- **Hybrid Tray Mode (user + proposal):** Toggleable `Keep in System Tray` setting, defaulting to **OFF** so no tray icon appears unless opted in.
- **Multi-monitor & Full Access (user + proposal):** Auto-detect all monitors; categorized standard tabs + `Advanced` tab for remaining/vendor codes + Manual Raw VCP Read/Write; fallback probing if a monitor's capabilities string fails.
- **Safety Guards (proposal):** Confirmation prompts before Input Source switch, Power Mode off/standby, and Factory Reset codes.
- **Monitor NVRAM Save (design call):** Never call `SaveCurrentSettings` automatically (prevents monitor EEPROM wear and OSD pauses); expose an explicit `Save to Monitor` button in `Advanced`.
- **Fallback Discrete Controls (design call):** When a monitor's capabilities string cannot be read, universal enums (`0x8D` Mute, `0xD6` Power Mode) remain dropdowns while monitor-dependent discrete codes (`0x14`, `0x60`, `0xDC`) display current value + numeric/hex `Apply` instead of guessing unverified ports/modes.

### Left to the Builder
- MVVM helper choice (`CommunityToolkit.Mvvm` vs lightweight custom `ObservableObject`/`RelayCommand`).
- Exact tray icon implementation (`System.Windows.Forms.NotifyIcon` with `<UseWindowsForms>true</UseWindowsForms>` vs direct `Shell_NotifyIcon` P/Invoke).
- Exact single-instance IPC mechanism (named `Mutex` + `NamedPipeServerStream` vs registered Win32 window message).
- Exact icon/vector glyph artwork for the app window and tray icon.
- Exact tuning of slider debounce (within 50–100 ms), inter-command I²C pacing (30–60 ms), and retry count (1–2 retries).
- Exact MCCS 2.2a code coverage list (must cover all common Display, Color, Input, Audio, Power, OSD, and Reset codes plus clean fallback for any unlisted code).
