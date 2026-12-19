# GearBattery (BatteryTray v2): design

Date: 2026-12-19. Status: approved by the owner on 2026-12-19 ("Podes começar a montar o software… Tudo ok.").

## Intent and the why

The owner is a PC gamer who plays competitive shooters with FACEIT anti-cheat. They want one tiny tray app that tells them how much battery their wireless peripherals have and how long it lasts. That way they can close the vendor apps (MCHOSE HUB, LG HUB) for good and never be caught with a dead mouse or headset mid-match.

v1 exists and works: `src/BatteryTray.cs`, built with `build.cmd`. It reads two devices:
- AULA X5 Ultra, over the receiver and over the cable.
- MCHOSE V9 PRO, over the dongle and over the cable.

v1 also keeps a history, estimates time left and time to full, starts with Windows, and draws a ring widget in the taskbar. It costs about 0.05% CPU and about 5 MB of RAM.

v2 changes three things:
- It supports the owner's new mouse, a Logitech on a LIGHTSPEED receiver.
- It replaces the taskbar widget with a single tray icon and a popup.
- It gets a real identity: name, logo and colours.

## Goals

1. **Tray icon.** It always shows the app's own logo. It changes colour when any peripheral is at risk of dying. It shows no numbers.
2. **Popup.** Clicking the icon opens a popup above the taskbar with one row per device:
   - device icon and name;
   - the percentage;
   - the time remaining when discharging, or a bolt and the time to full when charging;
   - "a aprender…" when there is not enough data yet.
   - A second click, Esc, or a click outside closes it.
3. **"At risk" rule** (the owner's decision):
   - While a device's consumption is not yet learned, it is at risk below 15%.
   - Once consumption is learned, it is at risk when estimated use left is under 1 hour.
   - If the estimate is unstable, for example after a settings change, fall back to the percentage rule.
4. **Estimates that follow settings.** Consumption depends on settings such as polling rate (Hz), RGB and volume. The estimate therefore weights the most recent 30–60 minutes of use heavily, so a settings change is picked up without configuration.
5. **Logitech support.** Read the battery of the owner's **Logitech G PRO X SUPERLIGHT 2**, using HID++ 2.0.
   - Over the air, it connects through LIGHTSPEED receiver `046D:C54D`.
   - It charges only by cable; there is no POWERPLAY mat. When the cable is plugged in, the mouse also appears as its own wired USB device.
   - Charging must be detected in that wired state, as v1 already does for the AULA.
6. **Only connected devices appear.** A device that is off, asleep beyond reach, or unplugged gets no row in the popup and never affects the icon colour.
   - When no device is connected at all, the popup shows one quiet line saying so.
   - Support for the AULA stays in the code. It simply stays invisible while it is not connected.
7. **Keep what works.** AULA and MCHOSE support, wired-charging detection, the headset smoothing, history and autostart all stay.
8. **Identity.** A name (options proposed to the owner), a logo that reads at 16×16 px, and a colour scheme for the icon states and the popup in Windows light and dark themes.

## Identity (decided by the owner, 2026-12-19)

- **Name:** GearBattery. The exe becomes `GearBattery.exe`; app data moves to `%LOCALAPPDATA%\GearBattery`.
- **Symbol: "Arco de barras".** An open ring of 4 bar segments on the golden-ratio grid (64-unit grid, centre 32,32; centreline radius 19.416, stroke 9.17; gap 52.5° centred at 45°, top-right; 9° between segments). Normal: first segment cyan, the rest ink. At risk: only the first segment remains, in the risk colour; the other three dim. The shape changes, not only the colour.
- **Palette: Ciano elétrico.** Energy and charging #00E5FF; risk #FF4A1C; dark ground #161618; text #F2F2F2. On light backgrounds both accents get darker variants so they reach the contrast rule.
- **Wordmark:** "Gear" in ink plus "Battery" in cyan, weight 600 (the "Engrenagem" lettering). Inside the app, Segoe UI Variable.
- **Popup and app icon:** squircle app icon in #161618 with the symbol. The popup follows the "Duplo neon" board's layout, recoloured to Ciano.

## Non-goals

- Settings for the devices themselves (DPI, RGB, EQ). The vendor apps keep that job.
- An installer, an updater, or any network access.
- Universal support for every brand at once. Brands are added one at a time, as the owner needs them (phase 5).

## Anti-goals (a failure even if it works)

- Anything a gamer could feel:
  - CPU use above about 0.1% average;
  - RAM above about 10 MB;
  - any disk or HID activity bursts during play beyond the current polling.
- Anything an anti-cheat could object to. This covers CS2's VAC, FACEIT AC, Riot Vanguard, EasyAntiCheat and BattlEye. The app is a plain user-mode process and must never do any of the following:
  - inject into other processes;
  - set global keyboard or mouse hooks;
  - install or load a driver of any kind. Vanguard in particular blocks vulnerable drivers.
  - open handles to game processes or read their memory;
  - overlay or draw over games;
  - use undocumented system calls.
  
  It may only talk to its own peripherals over standard HID, the same way the vendor apps do, and read public shell state.
  
  Phase 2 also removes v1's out-of-context WinEvent hooks and its fullscreen detection, both of which existed only for the taskbar widget. That shrinks what the app touches even further.
- Windows notifications or sounds of any kind.
- Fighting the vendor apps. If LG HUB or MCHOSE HUB is open at the same time, both must keep working.

## Constraints

- C# 5 on .NET Framework 4.x, compiled with the in-box `csc.exe` (`build.cmd`). The output is a single exe with no dependencies.
- Windows 11, with both light and dark themes.
- The UI language is Portuguese (pt-PT).
- The exe currently lives in the folder of a Claude session. Moving it to a durable folder is the owner's decision and is outside this design.

## Approaches

| | Approach | Trade-off |
|---|---|---|
| **Chosen** | Keep v1's base: C# / .NET Framework, one exe. | About 5 MB RAM and near-zero CPU, the runtime ships with Windows, and all working device code is reused. |
| Considered | Rewrite in Rust or C++ (Win32). | 1–2 MB RAM, but a full rewrite for a difference a gamer cannot feel, since CPU is already near zero. |
| Dropped | Web UI (Electron, Tauri, WebView2). | Easiest pretty UI, but 30–150 MB of RAM goes against "very light for gamers". |

The owner handed the "how" to the builder. The chosen approach is the builder's call, stated to the owner.

## Phases (order agreed with the owner)

1. **Logitech LIGHTSPEED.**
   - Find the HID++ interface (vendor usage page `0xFF00`, short report `0x10` and long report `0x11`).
   - Find the battery feature through the root feature `0x0000`: prefer `0x1004` (Unified Battery), else `0x1000`, else `0x1001` (voltage, converted to % with the usual curve).
   - Poll and listen for battery events.
   - Use a software ID that does not clash with LG HUB.
   - Detect charging over the cable.
2. **Tray icon and popup.**
   - Remove the layered taskbar widget and its placement and game-mode logic.
   - Draw the tray icon in normal and at-risk states, regenerating it only when the state changes.
   - The popup is created on click and released on close.
3. **Identity.** Name options, logo, and the icon and popup colour scheme. These are shown to the owner as images before being built in. This phase can be designed in parallel with phase 1.
4. **Time-based estimates.** Add the recent-use weighting and the stability check, and switch the at-risk rule from percentage to time once a device is learned.
5. **Every brand, mice, headsets and keyboards.** The owner's goal: the user only plugs the device in (or pairs it) and it appears; there is no setup and no vendor app.
   - The app ships a library of per-brand readers and picks one automatically from the USB vendor and product IDs. There is no universal battery protocol, so each brand needs its own reader; the user never sees this.
   - Bluetooth devices first, using the battery level Windows already exposes (covers many keyboards and headsets of any brand).
   - Then, by how common they are with gamers: Logitech (HID++, also keyboards), Razer, SteelSeries, Corsair, HyperX, ASUS ROG, Glorious, Pulsar, Lamzu, Wooting, Keychron and similar.
   - Public reverse-engineered protocol notes exist for most of these (for example the HeadsetControl, Solaar, OpenRazer and rivalcfg projects). Read them for the protocol facts only; do not copy their code, as most are GPL.
   - A device the app does not know yet is not shown; a short "device not supported yet" note in the popup is an open question for the owner.
   - Each reader only sends the brand's own battery query over HID. No drivers and nothing that changes device settings.

## Builder's calls (stated to the owner, open to correction)

- **Devices that report battery in coarse steps**, such as the MCHOSE, which jumps about 10% at a time:
  - Goal 4 cannot hold for these devices within 30–60 minutes.
  - They stay on the 15% rule until a longer window shows enough real changes to estimate from.
  - A device counts as "learned" only once its estimate passes the stability check.
- **Phase 2 before phase 3:** phase 2 uses placeholder art. The final icon goes in only after the owner approves the identity in phase 3.

## Left to the builder

- The exact HID++ request sequence, the software ID, and the polling interval.
- The voltage-to-% curve, if the mouse only offers `0x1001`.
- How the estimate weights recent use: the window and the decay. It must meet goal 4.
- The definition of an "unstable" estimate in goal 3.
- The popup's size, layout and animation, within the identity chosen in phase 3.
- The order of the work inside each phase.
- How each phase is verified, for example against the real devices or with `--check`.
