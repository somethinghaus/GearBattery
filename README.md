<div align="center">

<img src="docs/assets/banner.png" alt="GearBattery: the popup above the Windows taskbar shows two mice, a headset charging and a keyboard at 3%" width="100%">

<sub>Demonstration. Razer and SteelSeries support is in beta. Not affiliated with the brands shown.</sub>

# GearBattery

**Battery levels of your wireless mouse, headset and keyboard, in one tray icon.**

[Download](../../releases/latest) • [Supported devices](#supported-devices) • [Anti-cheat](#is-it-safe-with-anti-cheat) • [What is new](CHANGELOG.md) • [Contribute](CONTRIBUTING.md)

</div>

Each peripheral brand wants its own app running in the background just to tell you the battery level. GearBattery replaces that with one small icon next to the clock. Click it to see every connected device, how much charge is left and how long it will last. It stays quiet until something is about to run out.

<div align="center">

<a href="https://github.com/somethinghaus/GearBattery/blob/media/trailer.mp4"><img src="https://raw.githubusercontent.com/somethinghaus/GearBattery/media/preview.gif" alt="Trailer preview: one click on the tray icon opens a popup with the battery of a mouse, a headset and a keyboard" width="640"></a>

**[Watch the trailer](https://github.com/somethinghaus/GearBattery/blob/media/trailer.mp4)** (33 seconds, with sound)

<sub>Example data. Not affiliated with the brands shown. [Credits](https://github.com/somethinghaus/GearBattery/blob/media/README.md)</sub>

</div>

## Features

- **One icon for all your devices.** When any device drops below your alert level, one bar turns orange and the others dim, so the change shows even without colour.
- **Percentage and time.** It shows time left on battery and time until full while charging. Until it has learned how your devices drain, it says *learning…* instead of guessing.
- **Battery history.** Click a device to see its last 24 hours, 7 days or 30 days, with its charges marked. It stays on your PC.
- **Only what is connected.** A device that is off or out of range is not listed.
- **Silent reminders.** It tells you once when a device needs charging, and once when it is full. It never plays a sound and never shows anything while a game or video is full screen.
- **Your own pictures.** Use a photo of your own device. A white background is removed automatically.
- **Per-device settings.** Rename a device, hide it, or give it its own alert level.
- **Mouse, keyboard or screen reader.** Open the popup with a shortcut (off by default), walk through it with the arrow keys, or have it read aloud. Animations follow your Windows setting, or your own choice.
- **15 languages.** It follows your Windows language. You can also pick one in Settings.
- **Light and dark.** It follows the Windows theme, or you can force one.

<img src="docs/assets/your-gear.png" alt="A pink PRO X SUPERLIGHT 2 and a black DeathAdder V2 Pro beside the popup, which shows the same two pictures in their rows" width="100%">

<sub>Mouse photos by [Solomon203](https://commons.wikimedia.org/wiki/File:Logitech_Pro_X_Superlight_2_sample_20231216.jpg) and [FingerWiki](https://commons.wikimedia.org/wiki/File:Razer_DeathAdder_V2_Pro_Wireless_on_a_mousepad.jpg), background removed, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). The images on this page that contain them are under the same licence. The app itself ships with icons only.</sub>

<img src="docs/assets/history.png" alt="History view: 7 days of a PRO X SUPERLIGHT 2 as bars, blue where it charged and orange where it ran low" width="334">

<sub>Example data.</sub>

## Supported devices

| Brand | How it connects | Tested with |
| --- | --- | --- |
| Logitech (HID++ 2.0) | LIGHTSPEED, Unifying and Bolt receivers, or the USB cable | PRO X SUPERLIGHT 2 |
| AULA | 2.4 GHz receiver or cable | X5 Ultra |
| MCHOSE | 2.4 GHz receiver or cable | V9 PRO headset |
| Pulsar, LAMZU, ATK, VXE, VGN, WLMouse, VAXEE, Glorious, G-Wolves, Attack Shark and more mice (beta) | 2.4 GHz receiver or cable: hundreds of USB IDs that share a few chip makers' protocols | Not tested by us. Built from the protocols documented by [BatteryHub](https://github.com/krisgfx9/Wireless-Device-Battery-Monitor) |
| ASUS ROG and TUF (beta) | Mice, keyboards, and the Pelta, Delta II and Cetra Open headsets, over their receiver or cable | Not yet tested on hardware (BatteryHub). No sample reply was documented, so this is the least certain row |
| Keyboards (beta) | AJAZZ, AULA, EPOMAKER, Akko, MonsGeek, NuPhy, CHERRY, IQUNIX, ENDORFY and others, over their receiver | Not yet tested on hardware (BatteryHub) |
| Controllers (beta) | 8BitDo, GameSir, Flydigi and MOJHON, over their receiver or cable | Not yet tested on hardware (BatteryHub) |
| Keychron mice, JBL Quantum and Jabra headsets (beta) | Their receiver or cable. For Jabra, two USB IDs so far | Not yet tested on hardware (BatteryHub) |
| ZOWIE DW mice (beta) | Their 2.4 GHz receiver | Not yet tested on hardware |
| Razer headsets (beta) | BlackShark V2 Pro, V2 HyperSpeed, V3, V3 Pro and V3 X; Barracuda X (2021) and X Chroma; Kraken V4; Nari | Not yet tested on hardware |
| Razer mice (beta) | HyperSpeed dongle or the USB cable | Not yet tested on hardware: built from the protocol documented by [OpenRazer](https://openrazer.github.io) |
| SteelSeries (beta) | Arctis, Arctis Pro and Arctis Nova headsets, Arctis GameBuds; Aerox, Prime and Rival wireless mice | Not yet tested on hardware: built from the protocols documented by [HeadsetControl](https://github.com/Sapd/HeadsetControl), [rivalcfg](https://github.com/flozz/rivalcfg) and BatteryHub |
| HyperX (beta) | Cloud II, Cloud III, Cloud III S, Cloud Alpha, Cloud Alpha 2, Cloud Flight and Cloud Stinger 3 wireless headsets; Pulsefire wireless mice | Not yet tested on hardware (HeadsetControl, BatteryHub) |
| Corsair (beta) | Void, HS70, HS80 and Virtuoso wireless headsets; some wireless mice. One device per receiver: the first one linked | Not yet tested on hardware (HeadsetControl, BatteryHub) |
| Logitech headsets (beta) | PRO X 2 LIGHTSPEED | Not yet tested on hardware (HeadsetControl) |
| Any Bluetooth device (beta) | Mice, keyboards and headphones Windows already knows the battery of | Not yet tested on hardware |
| AirPods and Beats (beta, off by default) | Their Bluetooth broadcast, listened to for about 3 seconds a minute and only while they are connected. Steps of 10%; the same model nearby could be mistaken for yours. Turn it on in Settings | Not yet tested on hardware (BatteryHub) |
| Any USB device that declares its battery (beta) | The standard HID battery value, any brand | Not yet tested on hardware |

Logitech keyboards on the same receivers work too. Razer support is a beta for mice (Viper, DeathAdder, Basilisk and others): if you own one, telling us whether it works is the most useful thing you can do. ZOWIE CW mice are not supported yet, and neither is the first Pulsar 1K dongle, which can hang when asked.

Over their receiver, keyboards in the beta table are asked once every 10 minutes, and when you open the popup, so they can sleep.

Plug in anything else that says it is wireless and it still shows up, marked "not supported yet". Click it: GearBattery copies its name and USB IDs (never its serial number) and opens a pre-filled GitHub issue, so the next release can read it.

> [!NOTE]
> GearBattery reads the battery through the same vendor channel the official apps use, so you can close the brand's app. Logitech G HUB can stay open at the same time.

## Install

1. Download `GearBattery.exe` from the [latest release](../../releases/latest).
2. Run it. The icon appears in the system tray; drag it out of the overflow area (^) if you want it always visible.
3. Right-click the icon → **Settings…** → turn on **Start with Windows**.

There is no installer and no account. Settings are stored in your user registry (`HKCU\Software\GearBattery`). Learned history and your device pictures are stored in `%LOCALAPPDATA%\GearBattery`.

> [!TIP]
> The exe is new and not code-signed, so SmartScreen or your antivirus may warn about it. Before you allow it, you can check that it is the file built from this code:
>
> - `Get-FileHash .\GearBattery.exe` must match the SHA-256 in the release notes.
> - `gh attestation verify GearBattery.exe --repo somethinghaus/GearBattery` confirms that GitHub built it from this repository.
>
> If either does not match, don't run it. You can also [build it yourself](#build-from-source).

## What it costs

One copy left running through a normal day with a mouse and a headset, on a Ryzen 5 5600X (12 threads), Windows 11 build 26300, December 2026:

| | |
| --- | --- |
| Program | Under 400 KB, a single file |
| Processor | 5.4 seconds in 7.8 hours: 0.02% of one core |
| Memory in Task Manager | about 1 to 4 MB |
| Memory reserved, mostly paged out | 24 MB |
| Network | none |

It wakes up every 30 seconds to ask for the battery, and when Windows says a device was plugged in or removed. How this was measured is in the [case study](docs/case-study.md).

## Privacy

No account, no telemetry, no update checks. GearBattery makes no network connections. If you click a "not supported yet" device, your browser opens a GitHub issue with its name and USB IDs filled in; nothing is sent until you submit it. Settings, history and pictures stay on your PC.

## Is it safe with anti-cheat?

GearBattery was built to stay out of the way of VAC, FACEIT, Riot Vanguard, Easy Anti-Cheat and BattlEye:

- no keyboard or mouse hooks, no input injection, no drivers;
- it never opens, reads or scans other processes. It only asks Windows whether something is full screen, so it can stay quiet;
- it draws nothing over games. Its popup opens only when you click the icon or press your shortcut.
- it does not use the network at all.

It only opens the vendor's battery channel of your devices (not their input channels), and it sends battery queries only.

> [!IMPORTANT]
> No third-party tool can carry a guarantee from an anti-cheat vendor. This is a description of what the code does; the code is here for you to check.

## Known limits

- Everything marked beta above was written from documentation and has not met the real device. Models from the shared list are only shown once they have answered; until then they say "not supported yet".
- The BlackShark V2 Pro (2023) answers only in a temporary "remote" mode. GearBattery turns it on for the question and off right after. Everything else is only asked, never changed.
- Razer BlackShark V3, V2 HyperSpeed, Barracuda X Chroma and Kraken V4 headsets are asked at most once every 5 minutes, because asking more often can cut their radio link. After you switch one on, it can take that long to appear.
- Some headsets report in steps of 10% and flip between two of them, so the percentage can jump. The time left allows for that, but it stays an estimate.
- A receiver that does not say "wireless" in its name, and is not a supported brand, is not listed.
- A headset connected by Bluetooth and by its receiver at the same time can appear twice.
- Windows 10 and the translations need more testing by the people who use them.

## Build from source

You only need Windows. The C# compiler for .NET Framework 4 ships with it.

```powershell
git clone https://github.com/somethinghaus/GearBattery.git
cd GearBattery
.\build.cmd          # builds GearBattery.exe
.\tests\run.cmd      # runs the unit tests
.\build.cmd dev      # adds the developer tools (--uitest, --langcheck, --readme)
```

Translations live in [`lang/`](lang/), one `Key = Text` file per language. To try a change without building, copy the file to `%LOCALAPPDATA%\GearBattery\lang\` and restart the app. Keep the `{0}`, `{1}` placeholders as they are.

## Credits

Device icons are from [Material Symbols](https://github.com/google/material-design-icons) by Google (Apache 2.0; see [NOTICE](NOTICE)).
