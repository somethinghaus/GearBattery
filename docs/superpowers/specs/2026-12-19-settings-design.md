# GearBattery: Settings window (short design)

**Why.** The owner wants more customisation (rename a device, etc.) and expects people who are
not gamers to use the app too. The right-click menu cannot hold all of it without becoming messy.

**Approaches considered.**
1. More submenus in the tray menu. Rejected: deep menus are hard to use and to discover.
2. A small Settings window in the Windows 11 style, opened from the menu and from the popup (chosen).
3. A settings page inside the popup. Rejected: the popup closes on focus loss, so a file dialog
   (change picture) or typing a name would close it.

**Window.** One scrolling page, changes apply at once (no Save button), themed like the popup.
- General: Start with Windows (toggle) · Theme: System / Dark / Light · Show time estimates (toggle).
- Alerts: Low battery alert 5–25% · Remind me to charge (toggle) · Tell me when fully charged (toggle).
- Devices: one card per device GearBattery knows, connected or not, with its picture/icon and status:
  Name (text box, empty = model name) · Picture: Choose… / Default · Low battery alert: Same as
  general / 5–25% · Show in GearBattery (toggle).
- About: version, free and open source, icon licence · Reset settings (asks first).

**Menu.** Open GearBattery · Settings… · ─ · Quit. The popup header gets a settings button.

**Rules.** A hidden device does not appear in the popup or tooltip and never makes the icon go red
or sends a reminder. A device's own alert overrides the general one. "Fully charged" is silent,
once per charge, held while a game is in front, like the charge reminder (on by default).
With time estimates off, rows show only "charging" or "fully charged". The theme option applies to
the popup, menu and Settings; the tray icon always follows the taskbar.

**Storage.** HKCU\Software\GearBattery (Theme, ShowTimes, NotifyFull) and
HKCU\Software\GearBattery\Devices\<key> (Name, Hidden, LowBattery). Nothing leaves the PC.
