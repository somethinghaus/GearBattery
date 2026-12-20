# Any device: plug it in and it shows up (design, 20 Dec)

## Intent
The owner: "Eu gostava que houvesse algo para conseguir detetar qualquer dispositivo, era so conectar."
A wireless mouse, headset or keyboard appears in the popup as soon as it is plugged in, with no setup.
The battery reading cannot be promised for every product (2.4 GHz dongles have no common standard), so
the app reads what it can and says plainly when it cannot.

## Goals
1. Bluetooth: any paired, connected device that Windows knows the battery of (Windows keeps it for every brand).
2. USB/HID standard: any device whose HID descriptor declares a battery value (Generic Device Controls
   0x06/0x20 Battery Strength; Battery System 0x85/0x64 Relative State of Charge or 0x66 Remaining Capacity).
3. Unknown wireless dongle: a device whose product name says it is wireless (Wireless, Receiver, Dongle,
   LIGHTSPEED, HyperSpeed, Slipstream, 2.4…) and that no reader handles appears as
   "not supported yet"; clicking it sends its IDs as a GitHub issue (pre-filled, user-initiated).
4. More brand readers, beta: SteelSeries, HyperX, Corsair (facts from open-source projects, our own code).

## Non-goals and anti-goals
- No drivers, hooks, process access or network (anti-cheat promise). The report opens the browser; the app sends nothing.
- Never shows wired devices without a battery, UPS units or the laptop's own battery.
- An unsupported device never counts as "at risk", never gets a reminder and is never written to history.

## Approaches
- A. One generic reader beside the brand readers, sharing a single HID scan (chosen: one scan per device change, cheap).
- B. Ask Windows only (Bluetooth API): misses every 2.4 GHz dongle, which is where gamers are.
- C. A plug-in system per brand: more structure than a 200 KB app needs.

## Decisions (builder's calls, to check)
- Bluetooth battery: device property {104EA319-6EE2-4701-BD47-8DDBF425BBE5},2 on present device nodes;
  only devices whose name says mouse, keyboard or headset-like are shown (no phones, pens, controllers yet).
  Not testable on the owner's PC (no Bluetooth radio): beta.
- An unsupported device is a Device with `Unsupported = true`: shown with "—" and no bar.
- Brand readers declare which USB IDs they handle, so the generic reader never shows them twice.
