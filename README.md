<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/logo-dark.png">
  <img src="docs/assets/logo-light.png" alt="GearBattery logo" width="96">
</picture>

# GearBattery

**Battery levels of your wireless mouse, headset and keyboard, in one tray icon.**

[![License: MIT](https://img.shields.io/badge/License-MIT-00E5FF.svg)](LICENSE)
![Windows 10 and 11](https://img.shields.io/badge/Windows-10%20%7C%2011-161618.svg)
![Size](https://img.shields.io/badge/exe-160%20KB-161618.svg)

[Features](#features) • [Supported devices](#supported-devices) • [Install](#install) • [Anti-cheat](#is-it-safe-with-anti-cheat) • [Build](#build-from-source)

</div>

Each peripheral brand wants its own app running in the background just to tell you the battery level. GearBattery replaces that with one small icon next to the clock. Click it to see every connected device, how much charge is left and how long it will last. It stays quiet until something is about to run out.

<div align="center">
  <img src="docs/assets/popup.png" alt="The GearBattery popup with two mice, a headset charging and a keyboard at 3%" width="320">
</div>

## Features

- **One icon for all your devices.** When any device drops below your alert level, one bar turns orange and the others dim, so the change shows even without colour.
- **Percentage and time.** It shows time left on battery and time until full while charging. Until it has learned how your devices drain, it says *learning…* instead of guessing.
- **Only what is connected.** A device that is off or out of range is not listed.
- **Silent reminders.** It tells you once when a device needs charging, and once when it is full. It never plays a sound and never shows anything while a game or video is full screen.
- **Your own pictures.** Use a photo of your own device. A white background is removed automatically.
- **Per-device settings.** Rename a device, hide it, or give it its own alert level.
- **Keyboard shortcut.** Open the popup from anywhere (off by default).
- **15 languages.** It follows your Windows language. You can also pick one in Settings.
- **Light and dark.** It follows the Windows theme, or you can force one.

## Supported devices

| Brand | How it connects | Tested with |
| --- | --- | --- |
| Logitech (HID++ 2.0) | LIGHTSPEED, Unifying and Bolt receivers, or the USB cable | PRO X SUPERLIGHT 2 |
| AULA | 2.4 GHz receiver or cable | X5 Ultra |
| MCHOSE | 2.4 GHz receiver or cable | V9 PRO headset |
| Razer mice (beta) | HyperSpeed dongle or the USB cable | Not yet tested on hardware: built from the protocol documented by [OpenRazer](https://openrazer.github.io) |
| SteelSeries (beta) | Arctis and Arctis Nova headsets; Aerox, Prime and Rival wireless mice | Not yet tested on hardware: built from the protocols documented by [HeadsetControl](https://github.com/Sapd/HeadsetControl) and [rivalcfg](https://github.com/flozz/rivalcfg) |
| HyperX (beta) | Cloud II, Cloud III S, Cloud Alpha, Cloud Alpha 2 and Cloud Flight wireless headsets | Not yet tested on hardware (HeadsetControl) |
| Corsair (beta) | Void, HS70 and Virtuoso XT/SE wireless headsets | Not yet tested on hardware (HeadsetControl) |
| Logitech headsets (beta) | PRO X 2 LIGHTSPEED | Not yet tested on hardware (HeadsetControl) |
| Any Bluetooth device (beta) | Mice, keyboards and headphones Windows already knows the battery of | Not yet tested on hardware |
| Any USB device that declares its battery (beta) | The standard HID battery value, any brand | Not yet tested on hardware |

Logitech keyboards on the same receivers work too. Razer support is a beta for mice (Viper, DeathAdder, Basilisk and others): if you own one, telling us whether it works is the most useful thing you can do. Razer headsets use another protocol and are not supported yet.

Plug in anything else that says it is wireless and it still shows up, marked "not supported yet". Click it: GearBattery copies its name and USB IDs (never its serial number) and opens a pre-filled GitHub issue, so the next release can read it.

> [!NOTE]
> GearBattery reads the battery through the same vendor channel the official apps use, so you can close the brand's app. Logitech G HUB can stay open at the same time.

## Install

1. Download `GearBattery.exe` from the [latest release](../../releases/latest).
2. Run it. The icon appears in the system tray; drag it out of the overflow area (^) if you want it always visible.
3. Right-click the icon → **Settings…** → turn on **Start with Windows**.

There is no installer and no account. Settings are stored in your user registry (`HKCU\Software\GearBattery`). Learned history and your device pictures are stored in `%LOCALAPPDATA%\GearBattery`.

> [!TIP]
> Windows SmartScreen may warn you on the first run because the exe is new and not code-signed. Choose **More info → Run anyway**, or build it yourself from source.

## How light is it?

Measured over 5 minutes with a mouse and a headset connected:

| | |
| --- | --- |
| CPU | about 0.01–0.05% (Task Manager scale) |
| Memory in use | about 3–5 MB |
| Exe size | about 160 KB, a single file |

It does no polling loops. It waits for Windows to report device changes and for the devices to report their battery. The method and raw numbers are in the [case study](docs/case-study.md).

## Is it safe with anti-cheat?

GearBattery was built to stay out of the way of VAC, FACEIT, Riot Vanguard, Easy Anti-Cheat and BattlEye:

- no keyboard or mouse hooks, no input injection, no drivers;
- it never opens, reads or scans other processes;
- it draws nothing over games. Its popup opens only when you click the icon or press your shortcut.
- it does not use the network at all.

It only opens the vendor's battery channel of your devices (not their input channels), and it sends battery queries only.

> [!IMPORTANT]
> No third-party tool can carry a guarantee from an anti-cheat vendor. This is a description of what the code does; the code is here for you to check.

## Build from source

You only need Windows. The C# compiler for .NET Framework 4 ships with it.

```powershell
git clone <this repository>
.\build.cmd          # builds GearBattery.exe
.\tests\run.cmd      # runs the unit tests
.\build.cmd dev      # adds the developer tools (--uitest, --langcheck, --readme)
```

Translations live in [`lang/`](lang/), one `Key = Text` file per language. To try a change without building, copy the file to `%LOCALAPPDATA%\GearBattery\lang\` and restart the app. Keep the `{0}`, `{1}` placeholders as they are.

## Credits

Device icons are from [Material Symbols](https://github.com/google/material-design-icons) by Google (Apache 2.0; see [NOTICE](NOTICE)).
