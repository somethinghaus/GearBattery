# User pains: battery of wireless peripherals

Voice-of-customer research for the GearBattery landing page, December 2026. Every quote below was fetched and is verbatim; sources are public forums, support pages and GitHub issues. Reddit could not be read by the research tools, so sources lean towards Razer and Logitech support forums.

## 1. Vendor apps are heavy, buggy and want an account

- "Synapse 4 is still a buggy mess." — [Razer Insider](https://insider.razer.com/razer-synapse-4-55/synapse-4-is-still-a-buggy-mess-68555)
- "It's just wrong, that I've to login to use software tool" — [Razer Insider](https://insider.razer.com/razer-support-45/why-is-login-required-to-use-razer-products-26357)
- G HUB "can randomly start consuming ~120% CPU" — [Blizzard forums](https://us.forums.blizzard.com/en/wow/t/psa-manufacturer-keyboardmouse-config-software/798113)

Their words: bloat, bloatware, buggy mess, eating CPU, login.
GearBattery: one 160 KB exe, ~4 MB RAM, ~0.05% CPU, no account, no network.
Not solved: it does not replace vendor apps for DPI, RGB, macros or firmware.

## 2. The battery reading is wrong, stuck or jumping

- "Many Razer products will not display the correct battery level." — [Razer Insider](https://insider.razer.com/razer-support-45/razer-naga-v3-pro-has-a-bug-where-it-can-t-show-real-time-battery-level-90790)
- "G Hub on Windows reports reaming battery is 18% but HeadsetControl reports 66%" — [GitHub](https://github.com/Sapd/HeadsetControl/issues/169)

GearBattery: % plus time left, learned from real use; says "learning…" instead of guessing.

## 3. It dies mid-match with no warning

- "the mouse may suddently die in the middle of a game" — [Razer Insider](https://insider.razer.com/razer-support-45/basilisk-x-hyperspeed-low-battery-24945)
- "it would be frustrating if that happened in a competitive match" — same thread

GearBattery: a silent reminder before you queue, never during a full-screen game.

## 4. Fear of anti-cheat flags

- "I just deleted Logitech ghub and synapse" — [Razer Insider](https://insider.razer.com/general-discussion-6/anti-cheat-flagging-software-as-unauthorized-modification-or-software-41919)
- "I was banned I guess it was because of the logitech software" — [vlr.gg](https://www.vlr.gg/post/498469)

GearBattery: no hooks, no injection, no overlay, no drivers, never touches other processes; open source. Not certified by any anti-cheat maker: never promise "ban-proof".

## 5. Windows shows battery only for Bluetooth, not 2.4 GHz dongles

- "everything that comes up is Bluetooth." — [Tom's Hardware forums](https://forums.tomshardware.com/threads/how-can-you-check-the-battery-info-of-2-4ghz-wireless-peripherals-on-windows-10.3795298)
- Reply: "you'll need to get the manufacturer apps"

GearBattery: reads supported dongle devices directly.

## 6. Mixed-brand setups need several apps that clash

- Corsair lists G HUB, Synapse and SteelSeries GG as conflicting with iCUE: "This would be a perfect time to uninstall these." — [Corsair](https://www.corsair.com/us/en/explorer/gamer/accessories/list-of-programs-known-to-conflict-with-corsair-icue/)
- Demand: HeadsetControl's issues are full of battery requests for Corsair, SteelSeries, HyperX and Razer.

GearBattery: one icon across brands. Today: Logitech HID++, AULA X5, MCHOSE V9 PRO; Razer, ZOWIE, SteelSeries and HyperX planned.
