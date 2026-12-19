# Product

<!-- impeccable:product-schema 1 -->

## Platform

web
<!-- Note: the real target is a native Windows 11 tray app (C# WinForms, layered windows). "web" is recorded only because the schema has no desktop value; design follows Windows 11 shell conventions (tray icon, flyout above the taskbar, light/dark theme). -->

## Stack

C# 5 / .NET Framework 4 WinForms, compiled with the in-box csc.exe. No installer, single exe. Concept mockups are rendered from static HTML.

## Users

One PC gamer (the owner) who plays competitive shooters with FACEIT anti-cheat and talks on TeamSpeak. They want to know, at a glance, how much battery their wireless peripherals have, without keeping heavy vendor apps (MCHOSE HUB, LG HUB) open.

## Product Purpose

A tiny tray utility that shows the battery of any wireless peripheral (mouse, headset, keyboard and so on, from several brands) and how long it lasts. Success: the vendor apps can be closed and the user is never caught by a dead mouse or headset mid-match.

## Positioning

One neutral place for every peripheral's battery, across brands, that costs nothing at runtime (about 0.05% CPU, about 5 MB RAM), injects nothing into games and sends no notifications.

## Operating Context

- Lives in the Windows 11 taskbar notification area.
- Checked in quick glances, often after alt-tabbing out of a fullscreen game.
- The user's Windows theme can be light or dark.

## Capabilities and Constraints

- The tray shows a single minimal icon.
- Clicking the icon opens a popup. For each device the popup shows the percentage, the time remaining while on battery, and the time to full while charging.
- Charging over the cable must be recognised.
- The headset's level readings are smoothed so the number does not jump.
- The app learns estimates from history and says so while it does not yet have enough data.
- No Windows notifications.
- Must be FACEIT-safe: no injection, no hooks into other processes.
- Must be as lightweight as possible.
- Must start with Windows.
- Device support:
  - Already implemented: AULA X5 Ultra (receiver and wired) and MCHOSE V9 PRO (dongle and wired).
  - Planned: the Logitech LIGHTSPEED receiver 046D:C54D, through HID++.
  - Open decision: other brands, added one protocol at a time.

## Brand Commitments

- The name is not decided. The user asked for options, and ideas are welcome.
- The UI is in English, with 15 translations.
- The earlier widget used ring gauges, which the user picked over the alternatives.
- Desired feel, from the user: pretty, minimal, nuvemo-like polish, but with its own colour scheme.

## Evidence on Hand

There are no users, press or metrics. The only evidence is the measured runtime cost: about 0.05% CPU and about 5.4 MB working set.

## Product Principles

1. **Glance, don't manage.** One look answers "do I need to charge something?".
2. **Invisible cost.** The app must never be the reason a game stutters or an anti-cheat complains.
3. **Honest numbers.** The app shows estimates only when it has learned enough, and says when it is still learning.
4. **Brand-neutral.** The app belongs to the user's setup, not to any one peripheral maker.
