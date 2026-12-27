# GearBattery: project journal (raw material for the case study)

Notes kept while building, so the portfolio case study, the README and the landing page can be written from facts. Newest entries at the bottom of each section.

## 1. The problem

- Competitive PC gamers (CS2 on FACEIT, Valorant) use wireless mice and headsets from different brands.
- Each brand wants its own app open in the background (Logitech G HUB, MCHOSE HUB, Razer Synapse…) just to show battery. They are heavy, start with Windows and show notifications.
- The real pain: finding out the mouse or headset is dead in the middle of a match.
- Gamers distrust anything running next to an anti-cheat.

## 2. Product decisions

| Decision | Why |
|---|---|
| One tray icon, no numbers in the taskbar | v1 drew a ring widget in the taskbar; it needed window hooks and fullscreen detection. One icon is calmer and safer. |
| Icon changes shape *and* colour when a device is at risk | Colour-blind users; and it reads at a glance after alt-tab. |
| Click opens a popup with only connected devices | Off or unplugged devices are noise. |
| Low-battery threshold configurable: 5/10/15/20/25 % (default 15) | Asked by the owner during development; different devices die at different speeds. |
| Times shown only when learned ("learning…" otherwise) | Honest numbers. Consumption depends on polling rate, RGB, volume, so the estimate must learn. |
| No notifications, no sounds | Never interrupt a match. |
| English UI first, language pack later | Open source audience on Reddit. |

## 3. Safe with anti-cheats (VAC, FACEIT, Vanguard, EAC, BattlEye)

- Plain user-mode process. No drivers, no injection, no global hooks, no handles to other processes, no overlays.
- Talks only to the peripherals' own HID interfaces, the same way the vendor apps do.
- v2 removed v1's `SetWinEventHook` and fullscreen detection (they existed only for the taskbar widget). Verified by grep in the source: none of `SetWinEventHook`, `SHQueryUserNotificationState`, `UpdateLayeredWindow`, `FindWindow`, `GetForegroundWindow` remain.
- Uses its own HID++ software ID (0x0B), so it coexists with Logitech G HUB.

## 4. Engineering

- C# 5 on .NET Framework 4 (ships with Windows), compiled with the in-box `csc.exe`. One small exe, no dependencies, no installer, no network.
- Alternatives considered: Rust/C++ (1–2 MB RAM, but a full rewrite for a difference nobody feels); Electron/Tauri/WebView2 (30–150 MB RAM, against the product's promise).
- Per-brand readers chosen by USB vendor/product ID. There is no universal battery protocol.
  - AULA X5 Ultra (receiver and cable), MCHOSE V9 PRO (dongle and cable): reverse-engineered in v1.
  - Logitech: HID++ 2.0 over the LIGHTSPEED receiver. Feature discovery through the root feature, then Unified Battery (0x1004), Battery Status (0x1000) or Battery Voltage (0x1001).
  - Razer mice (beta, 20 Dec): the owner asked why Razer was not "automatic". It cannot be: Windows has no common battery report for 2.4 GHz dongles, so each brand needs its own reader. Razer's 90-byte feature report is documented by OpenRazer (a GPL Linux driver), so we wrote our own reader from those facts, not their code. The transaction ID changes by model (0x1F, 0x3F, 0xFF); the reader tries them in turn and remembers the one that answers, so no table of product IDs is needed. Shipped as a beta because no Razer hardware was available to test; Razer headsets use another protocol and stay out.
  - "Any device, just plug it in" (20 Dec): the owner wanted detection to be automatic for everything. The honest version: every wireless device *appears*; the battery is read where a route exists. Three layers, tried in order with no setup: (1) Bluetooth, where Windows already keeps the battery of every brand; (2) the HID standard battery value some USB devices declare; (3) brand readers (SteelSeries, HyperX, Corsair, the PRO X 2 headset) written from facts documented by HeadsetControl and rivalcfg. Anything left that says it is wireless shows as "not supported yet", and one click opens a pre-filled GitHub issue with its name and USB IDs (no serial numbers), so users grow the list. Design decision: an unsupported row never turns red and never sends a reminder, because a 0 % it cannot read is not a 0 % battery.
- Tests without a framework: a second exe compiled from the same sources runs 15 tests (HID++ framing, risk rule, rows, icon rendering).
- Rendering quality: the first popup used GDI+ text and looked rough at 100 % scale; switched to the Windows text engine (GDI ClearType). The tray icon is built as a PNG inside an ICO so edges keep their alpha (Bitmap.GetHicon jagged them).

## 5. Identity

- **Name.** Many rounds: GPT suggestions (Vesper, Still, Aurel…), electricity history (Leyden, Mho), gamer puns (Gear HP, Battlevel), descriptive (Cordless was dropped after a check found an existing Android app with that name). Rule adopted: verify every name against existing apps before proposing it. Chosen: **GearBattery**, plain and explanatory.
- **Symbol: "Bar Arc".** An open ring cut into three bars, like a battery gauge bent into a dial. The first bar, next to the opening, is the energy (cyan). At risk only that bar stays lit, in orange; the other two dim.
- **Golden-ratio construction.** 64-unit grid, centre 32,32. Radii follow φ: 24 → 14.83 → 9.17 → 5.67 → 3.50. Ring from the 1st to the 2nd circle (stroke 9.17 = the 3rd circle); opening = 360°/φ⁴ = 52.5°, centred at 45°. The bars are 5.67 apart (the 4th circle) with parallel sides. Every size is this one drawing.
- **Explorations:** six symbol directions were drawn as full systems; two were dropped for resembling the radiation trefoil and the Windows Settings gear.
- **Palette: Electric Cyan.** Energy/charging #00E5FF, risk #FF4A1C, ground #161618, text #F2F2F2. On light taskbars: cyan #007C8C and risk #C2360A for contrast. Three other palettes were explored and dropped.
- **Wordmark:** "Gear" in ink + "Battery" in cyan, semibold.
- **Device icons:** drawn from scratch on a 24 grid (egg-shaped mouse with wheel and button split, over-ear headset, keyboard). The owner called the first version amateur twice; the redraw uses filled silhouettes with cut-outs instead of outlines.
- **Your own device photos:** the owner wanted to see their real mouse and headset. Official product photos are the brands' copyright and can't ship in an open-source repo, so the app reads optional photos from `%LOCALAPPDATA%\GearBattery\devices\<device>.png` (e.g. `lg-sl2.png`). Each user adds their own; without one the drawn icon is used. The headset photo needed its background removed, including the white areas enclosed by the headband and the hinge ring.
- **Choosing a picture is one menu away:** right-click › Device pictures › (device) › Choose picture…. Any PNG or JPG works: a white background is removed automatically (also the white areas enclosed by the device, like the inside of a headband, while small highlights stay), the device is cropped and centred and saved at 128 px. "Use default icon" goes back to the drawn icon.
- **UI/UX pass over every state** (normal, low, low while charging, full, learning, one device, four with a long name, none; dark and light; 100–200 %): the light theme's text looked heavy because ClearType blended with black, fixed by drawing text against its background colour; long names now end in an ellipsis; drawn icons sit on a tile the size of the photos so rows align.
- **Interaction tested on the real windows** (`--uitest`, 23 checks): open from the icon, second click closes, Esc closes, clicking elsewhere closes, unplugging with the popup open shrinks it and keeps it on the taskbar, risk/charging states of the icon, tooltip, alert threshold menu.
- **Low-battery state, simulated** with `--demo --low`: the mouse row turns orange (9 %), and the tray icon dims the other bars, leaving only the orange one lit.

## 6. Measurements

Real runs on the owner's PC: Windows 11, 12 logical cores, Superlight 2 on LIGHTSPEED + MCHOSE V9 PRO on its dongle, sampled every 30 s for 5 minutes with the app running normally (not demo).

**Run 1** (device rescan every 5 s):

| | Value |
|---|---|
| CPU, whole run incl. start-up | 1.78 s in 300 s = 0.59 % of one core = **0.05 %** in Task Manager terms |
| CPU, steady state (after the first minute) | 0.63 s in 240 s = 0.26 % of one core = **0.02 %** total |
| Working set, steady | **4.5–4.7 MB** (peak 36.8 MB during start-up, then trimmed) |
| Private bytes | 20–24 MB (mostly the .NET runtime's committed memory, not in RAM) |

Run 1 missed the plan's budget (< 0.5 s of CPU per 5 minutes in steady state: it used ~0.78 s). The cause was re-enumerating HID devices every 5 s for each absent device. Windows already announces plugged devices (WM_DEVICECHANGE), so the fallback became 60 s.

**Run 2** (rescan every 60 s): 2.27 s in 300 s, but with a 0.94 s burst around minute 2 (a burst of Windows "device changed" messages, each one re-scanning every device). Handles climbed steadily (423 → 533): every poll parked a thread-pool thread for 2.5 s to check for a missing reply.

**Run 3** (one timeout timer, device-change messages coalesced, rescan every 60 s):

| | Value |
|---|---|
| CPU over 5 minutes after start-up | **0.31 s** = 0.10 % of one core = **0.009 %** in Task Manager terms |
| Working set | **~3 MB** (peak 36.7 MB during start-up, then trimmed) |
| Private bytes | 19–20 MB (the .NET runtime's committed memory) |
| Handles | 415 → 453; still rising slowly, to check on a 1-hour run |

Plan budget (< 0.5 s per 5 min) met.

To do before the README claims a comparison: measure G HUB and MCHOSE HUB on the same PC with the same method (no figures from memory).

## 7. Process

- Brainstorm → written design → implementation plan with 7 tasks → test-first implementation, one commit per task → final code review by a separate AI agent.
- Tools: superpowers (brainstorming, planning, TDD), impeccable and taste skills for design critique, a Figma-like canvas for the identity boards.

## Settings, reminders and the menu (19 Dec)

- **Charge reminder.** The owner asked for a nudge to charge "when I'm not playing". It is one silent
  Windows notification per discharge, held while anything is full screen (the shell's own
  "user is busy" state plus a full-monitor window check, both read-only desktop queries, so nothing
  touches a game process). A first build showed nothing: Windows rejects the notice if it is sent
  before the tray icon exists. Found from the API's return value, fixed by sending it after.
- **Device icons.** Hand-drawn glyphs read as amateur; outlined system icons read as unfinished
  next to the photos. Final set: filled Material Symbols (Apache 2.0, credited in NOTICE), drawn
  from their SVG paths by a ~100-line parser, so they stay vector-sharp at every scale.
- **Right-click menu.** The stock WinForms menu (text sitting high, black triangles, square
  highlight) was replaced by a Windows 11 style renderer, then cut down to Open, Settings, Quit.
- **Settings window.** The owner wanted renaming and more options, and expects non-gamers to use the
  app. A menu could not hold it, so: one Windows 11 style page, changes apply at once. Per device:
  name, picture, own alert level, show/hide. General: theme, time estimates, alerts, "tell me when
  fully charged". About and Reset. The window exists only while open, to keep the app at a few MB.
- **Keyboard shortcut.** Off by default, recorded in Settings (click, press keys; Backspace turns it
  off). Uses RegisterHotKey, so Windows only tells the app when that exact combination is pressed:
  no keyboard hook, nothing an anti-cheat would flag. Combinations that would swallow typing
  (a plain letter, Shift+letter, Ctrl+C) are refused with a short explanation; one already used by
  another app is reported, not silently lost. Tested with a real keypress.
- **Language pack.** 15 languages (en-US, en-GB, pt-PT, pt-BR, es, fr, de, it, pl, ru, tr, ja, ko,
  zh-Hans, zh-Hant), each a plain `lang/<code>.txt` file embedded in the exe, so anyone can contribute
  a translation on GitHub. The app follows the Windows language unless one is picked in Settings.
  Tests check that every language has every text with the same {0}/{1} placeholders, and a
  `--langcheck` run opens Settings and the popup in every language and fails if any text is cut,
  sits under a button or a button is too narrow. It also caught that Japanese, Korean and Chinese
  fell back to a taller font that touched the level bar: each now uses its own Windows UI font, with
  the brand and the percentages kept in Segoe. Translations were written by the developer's AI
  assistant and still need a native speaker’s eye.
- **Release review.** Two fresh AI reviewers read the whole branch: one for code, one for security and
  anti-cheat. They found nothing that touches a game (no hooks, no handles to other processes, HID access only to
  vendor collections, no network). They also found six real problems, each fixed test-first: the
  fully-charged notice never fired with real devices, the Settings window leaked handles on each
  rebuild, a 12 MP photo import used ~200 MB, an unknown Logitech cable device could hide the mouse
  for good, one corrupt history line dropped the rest, and a device-declared report length could
  overflow the read buffer. The test tools, which fake keystrokes, no longer ship in the release exe.

## A slow handle leak that was not a leak (20 Dec)

A 15-minute watch of the running app showed its handle count climbing by about 10 a minute and
never falling. Counting the handles by type found the culprit: 2 thread handles and 8 events a
minute. The 30-second poll ran on .NET's shared thread pool, which retires its idle thread between
polls and starts a new one for the next. A finished thread keeps its handle and four events until a
garbage collection, and an app this frugal almost never triggers one, so they piled up for hours.
All periodic work now runs on one thread of its own. It was tested first: the same thread on every
tick, a delayed check that runs once however often it is armed, jobs posted between ticks, and a
failed poll that does not stop the polling.

## "20 minutes left", for days (25 Dec)

The owner noticed the headset had said 20 minutes left since the day before, after hours of use. It
reports its battery in steps of 10 and flips between two neighbouring steps for hours. The estimate
counted every flip down as 10% used within minutes and ignored the flips up. It now learns only from
levels not seen before in that discharge, adds up time in use across sessions (the app notes when a
device goes off), skips drops that happened while the device was off, and counts down between steps.
Replayed on the owner's own history, the same moment went from 20 minutes to about 8 hours.

## Getting ready to be downloaded (26 Dec)

Another Windows shell project went viral that week, and Microsoft Defender blocked its download as a
trojan, apparently by mistake. GearBattery is unsigned too, so the release was prepared for doubt:
the exe now carries its name, version and icon; GitHub builds it from the tagged code, publishes the
SHA-256 and a signed build record, and stops at a draft for a human check. The README lists what
is untested and gives the cost of a real day: 5.4 seconds of processor time in 7.8 hours.

## A popup that moves (26 Dec)

The popup rose for 120 ms and then everything jumped: levels, height, closing. It now runs on springs
that keep their place and speed, so a click halfway turns it around. Frames follow the screen
instead of a 64-a-second timer: 66 to 75 in the entrance on a 319 Hz display, and none at rest.

Testing changed three things. The first run showed no movement at all: this Windows had animations
switched off, as many gaming PCs do, so there is now a setting that starts as Windows has it. Redrawing
everything while only sliding cost 213 ms of processor time per opening; drawing only what changes
brought it to 50 to 90. And Control.Invoke left an event handle behind for every frame, hundreds after
twenty openings; a plain window message leaves four.

## One symbol, not four (26 Dec)

The owner noticed that the tray icon and the logo were not the same shape, and that the icon looked
worse than its neighbours. Both were true. The code had four hand-tuned versions of the ring. A capture
of the real taskbar showed Windows drew ours pixel for pixel, so the drawing was at fault: it used
14 of the 16 pixels and cut them into four thin pieces.

The new symbol has three bars, and every measure comes from the golden series, the spaces included.
The tray, the popup, the exe and the site share it. It fills its square, and small sizes are drawn
eight times larger and averaged, because the smoothing of GDI+ was heavier on one side.

Time left lost its days the same day. "2 d" reads as a date, but the estimate counts hours of use.

## Hundreds of mice, a handful of questions (26 Dec)

The owner wanted to match BatteryHub, a larger open-source app, device for device. Its source showed that
most esports brands build on the same few chips, so a table of 447 USB IDs and about 20 short protocols covers
them. The facts came from there; the code is ours. BatteryHub lists 45 of those IDs as tested on hardware.
We have tested none, so the app shows a model from this table only after it has answered.

Three choices differ from theirs. This table asks exact USB IDs only, never a whole vendor, because one Pulsar
dongle hangs when asked in the wrong protocol. A device that stays silent is left alone after three tries.
And in this table a protocol either sends one fixed question, or has each request checked
against a list of allowed ones right before it is written.
The exe grew from 238 KB to 273 KB.

A second pass the same day doubled the table to almost 900 USB IDs: ASUS ROG, more SteelSeries, HyperX and
Corsair, Keychron, JBL, Jabra, keyboards and the first controllers. Three rules came with it. Keyboards are asked
once in ten minutes, because one that is asked all the time cannot sleep. An answer that could be our own question
sent back is never read as 0%. And devices whose protocol sends the PC's clock, or goes on repeating the last
level after they are switched off, stayed out. None of it has met real hardware yet, so all of it is beta.
The exe is now under 350 KB.

## A number that was too old to show (26 Dec)

The owner's headset sat at 20% for two hours on its cable. Unplugged, it said 80% within a minute. On the cable
it repeats the level from before the charge, and the history showed no charge where the number had ever moved.
The popup now shows a dash and "charging" for that headset, and no alert is raised until a new level arrives.

## Battery history (26 Dec)

The app had been writing levels down since the first week to estimate time left. A click on a device now shows them:
24 hours, 7 days or 30 days, inside the same popup, with no new window and no timer.

The first version was a line chart, correct but foreign to the app: "sloppy", in the owner's words. The second uses what
the app already had, the rounded level bar. Each hour, quarter of a day or day is one small level bar: white in use, cyan
when it charged, orange when low, grey while the device was off. The scale went away, because the track is the 100%.
The headset that repeats an old level on its cable gets a cyan track with no level.

## AirPods, listening as little as possible (26 Dec)

AirPods broadcast their battery in steps of 10%, without saying whose they are. The option is off by default. When on,
the app listens for about 3 seconds a minute, only while a pair that Windows knows is connected, and it uses Windows'
own number when there is one. The 1% route needs a third-party kernel driver, so it was left out: it does not fit a
gaming PC with anti-cheat. Not yet tested on a real pair.

## One icon, one scale of spaces (26 Dec)

The taskbar showed a soft logo because the settings window lent it the 16 px tray icon and Windows stretched it to 24.
Every size now has its own drawing, on a dark rounded box. The owner liked the box and asked for it in the tray too. At
16 px the box already fills all that Windows gives, so the symbol shrank to leave 2 px of air. The box also ended the
separate drawings for light taskbars.

The margins had grown one by one: 10, 12, 16, 20 and 32. They now come from one golden scale, 8, 13, 21 and 34, and line
up by what the eye sees: the ink of the letters and icons, not their invisible boxes.
