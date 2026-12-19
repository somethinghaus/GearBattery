# GearBattery Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Turn BatteryTray v1 into GearBattery: a single tray icon ("Bar Arc") that changes shape and colour when a peripheral is at risk, a popup that lists only connected devices, and battery reading for the Logitech G PRO X SUPERLIGHT 2.

**Architecture:** Keep v1's single-exe C# base, now split into a few files under `src/`. A `Monitor` owns a list of `Device`s fed by per-brand readers (AULA, MCHOSE, Logitech HID++). The UI is a `NotifyIcon` whose icon is redrawn only when the overall state changes, plus a popup window created on click and disposed on close. A hidden window receives device-change broadcasts and is the UI thread's marshalling target.

**Tech Stack:** C# 5, .NET Framework 4.x, in-box `csc.exe`, WinForms + GDI+, Win32 HID via P/Invoke. No NuGet, no network.

**Spec:** `docs/superpowers/specs/2026-12-19-battery-tray-v2-design.md`

## Global Constraints

- C# 5 only: no `?.`, no string interpolation, no `nameof`, no expression-bodied members.
- One exe, no dependencies: `GearBattery.exe`, built by `build.cmd` from `src\*.cs`.
- Anti-cheat surface: no process injection, no global hooks, no `SetWinEventHook`, no drivers, no handles to other processes, no overlays, no undocumented calls. Only HID to our own peripherals and public shell state.
- Budget: CPU about 0.1% average or less, RAM about 10 MB or less, no extra HID or disk bursts during play.
- No Windows notifications and no sounds.
- UI copy in English. Strings fixed here: `learning…`, `full in <t>`, `<t> left`, `No devices connected`, `Start with Windows`, `Quit`.
- Colours: energy/charging #00E5FF, risk #FF4A1C, dark ground #161618, text #F2F2F2. On light grounds use cyan #007C8C and risk #C2360A (both ≥ 4.5:1 on #F3F3F3).
- Risk rule, phase 2: a connected device is at risk when level < 15 and it is not charging. Phase 4 adds the time rule; it is not in this plan.
- LG HUB and MCHOSE HUB may run at the same time; GearBattery must not break them.

## Review Focus

1. **Receiver plugged, mouse off or asleep.** HID++ answers with an error, or nothing. Expected: no row and no effect on the icon, never a stale percentage. Test in Task 3 (`ParseReply_ErrorMeansUnreachable`).
2. **LG HUB running at the same time.** Its replies arrive on our handle with another software ID. Expected: ignored. Test in Task 2 (`ParseReply_OtherSoftwareIdIgnored`).
3. **Light taskbar.** Expected: the icon stays visible (dark ink, darker cyan). Checked in Task 5 with the light preview PNG.
4. **Display scale 125–200 %.** Expected: icon drawn at 20/24/32 px, not a scaled 16 px; popup scaled with DPI. Checked in Task 5 and 6 previews.
5. **A device disconnects while the popup is open.** Expected: the row disappears and the popup resizes; no exception in `log.txt`. Test in Task 4 (`Rows_OnlyConnected`), plus a manual check in Task 6.

---

### Task 1: Device list, stable keys and a test harness

**Files:**
- Create: `src/Devices.cs` (move `Device`, `DevState` here; add `DeviceKind`)
- Modify: `src/BatteryTray.cs` (`Monitor` exposes a list; `History` keyed by string)
- Create: `tests/Tests.cs`, `tests/run.cmd`
- Modify: `build.cmd` (compile `src\*.cs`, output `GearBattery.exe`)

**Interfaces:**
- Produces:
  - `enum DeviceKind { Mouse, Headset, Keyboard }`
  - `class Device { string Key; string Name; string Model; DeviceKind Kind; DevState State; int Level; bool Charging; bool Full; bool Connected { get; } /* State == Ok */ ; void Accept(int raw, bool charging, bool full) }`
  - `Monitor.Devices : List<Device>` (fixed order: AULA `aula-x5`, Logitech `lg-sl2`, MCHOSE `mchose-v9`); `Monitor.Changed : Action`.
  - `History.Add(string key, char kind, int level, bool charging)`; `History.Estimate(Device d) : string`.
  - `static string History.MigrateKey(string old)` maps `"M"` → `"aula-x5"`, `"H"` → `"mchose-v9"`, anything else unchanged.
  - Tests: `GearBattery.Tests.Program.Main` prints `PASS n` or `FAIL <name>` and returns exit code 0/1.
- Namespace becomes `GearBattery` in every file.

- [ ] **Step 1: Write the failing tests** in `tests/Tests.cs`:
  - `History_MigratesOldKeys`: `MigrateKey("M") == "aula-x5"`, `MigrateKey("H") == "mchose-v9"`, `MigrateKey("lg-sl2") == "lg-sl2"`.
  - `Device_ConnectedOnlyWhenOk`: a device with `State = Off`, `Sleep`, `NoReceiver` has `Connected == false`; `Ok` gives `true`.
- [ ] **Step 2: Run** `tests\run.cmd` (compiles `csc /out:Tests.exe /main:GearBattery.Tests.Program src\*.cs tests\*.cs` and runs it). Expected: compile error, `MigrateKey` and `Connected` missing.
- [ ] **Step 3: Implement.** History lines become `key,time,level,kind,chg`; on load, run `MigrateKey` on the first field and rewrite the file once. `Rates` filters by key string. Store data in `%LOCALAPPDATA%\GearBattery`; if that folder has no `history.csv` and `%LOCALAPPDATA%\BatteryTray\history.csv` exists, copy it first.
- [ ] **Step 4: Run** `tests\run.cmd` and `build.cmd`. Expected: `PASS 2`, and `GearBattery.exe` builds.
- [ ] **Step 5: Commit** `src tests build.cmd`, message "Device list with stable keys and test harness".

### Task 2: HID++ 2.0 protocol (pure parsing)

**Files:**
- Create: `src/Hidpp.cs`
- Modify: `src/BatteryTray.cs` (`HidLink` gains a usage filter)
- Test: `tests/Tests.cs`

**Interfaces:**
- Produces:
  - `HidLink(ushort vid, ushort pid, ushort usagePage, ushort usage)`; `usage == 0` means any (keeps AULA/MCHOSE behaviour).
  - `static class Hidpp`:
    - `const byte Long = 0x11; const byte SwId = 0x0B;` (LG HUB uses other IDs; 0x0B keeps us distinct)
    - `byte[] Request(byte devIndex, byte featIndex, byte func, params byte[] args)`: 20 bytes, `[0]=0x11, [1]=devIndex, [2]=featIndex, [3]=(func<<4)|SwId`, args from `[4]`.
    - `bool IsOurReply(byte[] r, byte devIndex, byte featIndex, byte func)`: report 0x11, same device and feature, same function, low nibble of `[3]` == `SwId`.
    - `bool IsError(byte[] r)`: `[2] == 0xFF` (HID++ 2.0 error) or `[2] == 0x8F` (HID++ 1.0 error, e.g. device unreachable).
    - `bool IsEvent(byte[] r, byte featIndex)`: `[2] == featIndex` and low nibble of `[3]` == 0.
    - `struct Battery { int Level; bool Charging; bool Full; }`
    - `Battery Parse1004Status(byte[] r)`: `[4]` = state of charge %, `[6]` = charging status (0 discharging, 1 charging, 2 slow charging, 3 full, other = error).
    - `Battery Parse1000Status(byte[] r)`: `[4]` = level %, `[6]` = status (0 discharging, 1–2 charging, 3 full).
    - `int VoltageToPercent(int mV)`: piecewise-linear over (4186,100) (4067,90) (3989,80) (3922,70) (3859,60) (3811,50) (3778,40) (3751,30) (3717,20) (3671,10) (3554,5) (3500,0); clamp to 0–100.

- [ ] **Step 1: Write the failing tests:**
  - `Request_Layout`: `Request(1, 0x06, 1)` has length 20, `[0]==0x11`, `[1]==1`, `[2]==6`, `[3]==0x1B`.
  - `ParseReply_OtherSoftwareIdIgnored`: a reply with `[3]==0x11` (func 1, swId 1) gives `IsOurReply(r,1,6,1) == false`; with `[3]==0x1B` it is `true`.
  - `ParseReply_ErrorDetected`: `[2]=0xFF` → `IsError == true`; `[2]=0x8F` → `true`; `[2]=0x06` → `false`.
  - `Parse1004`: bytes `[4]=62,[6]=0` → Level 62, not charging; `[6]=1` → charging; `[6]=3` → Full and Level 100.
  - `Voltage`: `VoltageToPercent(4186)==100`, `(3500)==0`, `(3811)==50`, `(4300)==100`, `(3000)==0`.
- [ ] **Step 2: Run** `tests\run.cmd`. Expected: compile error, `Hidpp` missing.
- [ ] **Step 3: Implement** `Hidpp` and the `HidLink` usage filter (compare `caps.Usage` when `usage != 0`).
- [ ] **Step 4: Run** `tests\run.cmd`. Expected: all PASS.
- [ ] **Step 5: Commit**, "HID++ 2.0 parsing and HidLink usage filter".

### Task 3: Logitech reader on the real mouse

**Files:**
- Create: `src/Logitech.cs`
- Modify: `src/BatteryTray.cs` (`Monitor` creates and starts it; `--check` lists every device)
- Test: `tests/Tests.cs`

**Interfaces:**
- Consumes: `Hidpp`, `HidLink(…, usage)`, `Device`, `Monitor.Changed`.
- Produces: `class LogitechReader { LogitechReader(Device d, Action changed, Action<Device,char> log); void Start(); void Query(); void Retry(); }`.
  - Receiver link: `046D:C54D`, page `0xFF00`, usage `0x0002` (long collection), device index `0x01`.
  - Wired link: PID found in Step 1, same page and usage, device index `0xFF`. While it is connected, the receiver link is ignored and the device is `Charging` (as v1 does for the AULA).
  - Discovery on every (re)connection: root `IRoot.GetFeature` = feature index 0, function 0, args `[0x10,0x04]`, then `[0x10,0x00]`, then `[0x10,0x01]`; the first non-zero index in `[4]` wins.
  - Poll every 30 s with the battery "get status" function (function 0 for 0x1000, function 1 for 0x1004, function 0 for 0x1001); also react to events on the battery feature index.
  - No reply within 2 s, or an error reply → `State = Off` (no row).
  - Uses `Device.Accept` and the existing history logging (`'I'`/`'C'`).
- Pure helper: `static byte PickBatteryFeature(byte idx1004, byte idx1000, byte idx1001)` returns the first non-zero, else 0.

- [ ] **Step 1: Find the wired PID.** Ask the owner to plug the mouse cable in, then run `Get-PnpDevice -PresentOnly | ? InstanceId -match 'VID_046D'` and note the new PID with `MI_02&COL02` (or the interface with page 0xFF00). Record it as a constant in `Logitech.cs`. If the owner is away, ship with the receiver only and leave the wired constant at 0 (disabled).
- [ ] **Step 2: Write the failing tests:** `PickBatteryFeature(6,0,0)==6`, `(0,8,0)==8`, `(0,0,9)==9`, `(0,0,0)==0`; `ParseReply_ErrorMeansUnreachable`: feeding an `0x8F` reply to the reader's `OnReport` leaves the device `Connected == false`.
- [ ] **Step 3: Run** `tests\run.cmd`. Expected: compile error.
- [ ] **Step 4: Implement** `LogitechReader`. Expose `OnReport(byte[] r)` as internal so the test can drive it without hardware.
- [ ] **Step 5: Run** tests (PASS), `build.cmd`, then `GearBattery.exe --check <file>` with the mouse on. Expected: a line `SUPERLIGHT 2: Ok <n>% carregar=False`, with `<n>` matching LG HUB's reading within 5 points. Turn the mouse off and run again: `Off`.
- [ ] **Step 6: Commit**, "Logitech HID++ battery for the SUPERLIGHT 2".

### Task 4: Risk rule and popup rows (pure)

**Files:**
- Create: `src/Rows.cs`
- Test: `tests/Tests.cs`

**Interfaces:**
- Consumes: `Device`, `History.Estimate`.
- Produces:
  - `enum Accent { Normal, Charging, Risk }`
  - `static class Risk { bool IsAtRisk(Device d) }`: `d.Connected && !d.Charging && !d.Full && d.Level < 15`.
  - `static bool Risk.Any(IEnumerable<Device> ds)`.
  - `class Row { string Name; DeviceKind Kind; int Level; string Detail; Accent Accent; }`
  - `static List<Row> Rows.Build(IEnumerable<Device> ds, Func<Device,string> estimate)`: one row per connected device, in list order. `Detail` = the estimate text, or `learning…` when the estimate is null or starts with "learning"; `Full` → `fully charged`. `Accent`: Charging when charging, else Risk when at risk, else Normal.
  - `const string Rows.Empty = "No devices connected";`

- [ ] **Step 1: Write the failing tests:**
  - `Risk_Threshold`: Level 14 not charging → at risk; 15 → not; 9 charging → not; Off at 5 → not.
  - `Rows_OnlyConnected`: three devices, one `Off` → two rows, order kept.
  - `Rows_Detail`: estimate `"~3 h left"` passes through; estimate no estimate → `"learning…"`; Full → `"fully charged"`.
  - `Rows_Accent`: charging → Charging; level 9 → Risk; level 60 → Normal.
- [ ] **Step 2: Run** tests. Expected: compile error.
- [ ] **Step 3: Implement** `Rows.cs`.
- [ ] **Step 4: Run** tests. Expected: PASS.
- [ ] **Step 5: Commit**, "Risk rule and popup row model".

### Task 5: The "Bar Arc" tray icon

**Files:**
- Create: `src/Logo.cs`
- Modify: `src/BatteryTray.cs` (`--preview <dir>` writes the icon PNGs)
- Test: `tests/Tests.cs`

**Interfaces:**
- Produces:
  - `enum LogoState { Normal, Risk }`
  - `static Bitmap Logo.Render(int px, LogoState s, bool lightTaskbar)` for px 16, 20, 24, 32 (any other px uses the vector path).
  - `static void Logo.DrawSymbol(Graphics g, RectangleF box, Color ink, Color accent, LogoState s)`: vector version for the popup header and app icon.
- Geometry (64-unit grid, centre 32,32): centreline radius 19.416, stroke 9.17, butt caps; gap 52.5° centred at 45° (top-right); 4 segments separated by 9°, the first segment starting at the gap's clockwise edge. Normal: segment 1 accent, 2–4 ink. Risk: segment 1 risk colour, 2–4 ink at 30 % alpha.
- 16 px: radius 5, stroke 2, pixel-snapped (antialias off for straight parts, on for arcs), separators 22° so they survive at 16 px.
- Colours: dark taskbar ink #FFFFFF, accent #00E5FF, risk #FF4A1C; light taskbar ink #1B1B1F, accent #007C8C, risk #C2360A.

- [ ] **Step 1: Write the failing test** `Logo_Sizes`: for each px in {16,20,24,32} and each state, `Render` returns a bitmap of that size with at least one non-transparent pixel, and Normal and Risk differ in at least one pixel.
- [ ] **Step 2: Run** tests. Expected: compile error.
- [ ] **Step 3: Implement** `Logo.cs` and `--preview`, which writes `icon_<px>_<state>_<dark|light>.png` and an 8× enlarged sheet `icons.png`.
- [ ] **Step 4: Run** tests (PASS) and `GearBattery.exe --preview <scratch>`; look at `icons.png`. Expected: segments clearly separate at 16 px on both taskbars; the risk state is legible without colour (three dim segments).
- [ ] **Step 5: Commit**, "Bar Arc tray icon".

### Task 6: Tray icon + popup replace the widget

**Files:**
- Create: `src/Popup.cs` (replaces `Flyout`)
- Modify: `src/BatteryTray.cs` (`App`: `NotifyIcon`, hidden message window; delete `Widget`, `Rings`, `TrayIcon`, `Flyout`, old `Preview` sheets, WinEvent and fullscreen code and the P/Invokes only they used)

**Interfaces:**
- Consumes: `Rows.Build`, `Risk.Any`, `Logo.Render`, `Logo.DrawSymbol`, `Monitor.Devices`, `Theme`.
- Produces:
  - `class Popup : Form { static Popup Open(Monitor m, Point anchor); }`: created on click, disposed on close (Deactivate, Esc, second click on the icon).
  - `class MessageWindow : NativeWindow`: hidden top-level window; on `WM_DEVICECHANGE` (0x0219) calls `mon.RetryAll()`.
  - `App` keeps `SynchronizationContext ui` captured at start; `Monitor.Changed` posts `UpdateUi` to it.
  - `UpdateUi`: compute `LogoState` from `Risk.Any(mon.Devices)` and the taskbar theme; only when that pair changes, build a new `Icon` from `Logo.Render(SystemInformation.SmallIconSize.Width, …)`, assign it, and `DestroyIcon` the old handle. If the popup is open, refresh it.
  - Tooltip text: `GearBattery` plus one line per connected device, `"<Name> <Level>%"`.
- Popup layout (DIPs, scaled by window DPI): width 320; padding 16; header 40 with the symbol (20 px) and the wordmark "Gear" ink + "Battery" accent, Segoe UI Variable Display semibold 15; rows 64 each with 8 between: device glyph 20, name semibold 14, detail 12 in secondary text, percentage right-aligned semibold 20 with tabular figures, a 4 px level bar below (fill = accent for Charging, risk for Risk, ink at 85 % for Normal; track ink at 12 %); a bolt before the detail when charging. Empty state: one 48 px row with `Rows.Empty` in secondary text. Corners via `RoundAndTint`. Dark ground #161618, light ground #F3F3F3. Opens 12 px above the taskbar, aligned to the cursor's screen, with a 120 ms slide-up.
- Right-click menu unchanged: `Start with Windows`, `Quit`.

- [ ] **Step 1: Implement** `Popup`, `MessageWindow` and the new `App`, then delete the widget code.
- [ ] **Step 2: Verify the anti-cheat surface:** `grep -nE "SetWinEventHook|SHQueryUserNotificationState|UpdateLayeredWindow|FindWindow|GetForegroundWindow" src/*.cs` returns nothing.
- [ ] **Step 3: Run** `tests\run.cmd` (all PASS) and `build.cmd`; `GearBattery.exe --preview <scratch>` also renders `popup_dark.png`, `popup_light.png`, `popup_empty.png` with demo devices (SUPERLIGHT 2 62 %, MCHOSE 41 % charging, a keyboard at 9 %). Look at them. Expected: matches the canvas board; the 9 % row is the risk colour; the light popup passes contrast.
- [ ] **Step 4: Run the real app.** Click the icon: popup opens above the taskbar; second click, Esc and click outside close it. Unplug the MCHOSE dongle with the popup open: its row disappears, no new line in `log.txt`.
- [ ] **Step 5: Commit**, "Tray icon and popup replace the taskbar widget".

### Task 7: Rename, migration and footprint check

**Files:**
- Modify: `src/BatteryTray.cs` → rename to `src/App.cs`; `build.cmd`

**Interfaces:**
- Mutex `Local\GearBattery`. Run key value `GearBattery` = quoted exe path. On start, if a `BatteryTray` Run value or `%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\BatteryTray.lnk` exists, remove it and enable `GearBattery` autostart instead (one time; log it).
- Log file `%LOCALAPPDATA%\GearBattery\log.txt`.

- [ ] **Step 1: Implement** the migration and the rename.
- [ ] **Step 2: Ask the owner to quit BatteryTray** (right-click › Sair) so both do not poll the same dongles; then start `GearBattery.exe`.
- [ ] **Step 3: Footprint:** after 5 minutes idle, `Get-Process GearBattery | Select CPU, WorkingSet64`. Expected: CPU time grows by less than 0.5 s per 5 min; working set ≤ 10 MB after the popup closed once.
- [ ] **Step 4: Commit**, "Rename to GearBattery with autostart migration".

## Out of this plan

- Phase 4 (time-based risk and recent-use weighting) and phase 5 (more brands, Bluetooth). Each gets its own plan.
- A durable install folder for the exe: the owner's decision.
