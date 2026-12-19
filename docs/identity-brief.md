# Identity brief: a battery app for gamers' peripherals

This brief asked for **names**, **logo concepts** and **colour palettes** for a small Windows app. It is kept here as written for the identity work; the outcome is GearBattery, the Bar Arc symbol and the Electric Cyan palette.

## 1. The product in one sentence

One icon in the Windows taskbar that tells you how much battery your wireless mouse, headset and keyboard have, and only asks for attention when one is about to die.

## 2. The problem

- Every peripheral brand makes you keep its own app open: Logitech G HUB, Razer Synapse, SteelSeries GG and so on.
- Those apps are heavy, run in the background and show notifications.
- People often find out their mouse or headset is flat in the middle of a competitive match.

## 3. What the app does

- **In the tray:** **one icon**, the app's own, monochrome like the system icons.
- **Normal state:** neutral, white on a dark taskbar and black on a light one.
- **Risk state:** changes when **any** device is at risk. Risk means below the alert level (15% by default) or, once the app has learned how fast it drains, less than 1 hour of use. Risk must change the **shape** as well as the colour, for colour-blind users.
- **On click:** a popup opens above the taskbar with one row per connected device. Each row shows:
  - the device glyph (mouse, headset, keyboard) and its name;
  - the percentage;
  - the time left ("~14 h left") or, while charging, the time to full ("full in ~1 h 10");
  - "learning…" while there is not enough data yet.
- **Devices that are off** are not listed.
- **With nothing connected,** the popup shows one plain line saying so.
- **Right-click:** "Start with Windows" and "Quit".
- **No notifications or sounds,** ever.
- **Brands:** works across brands. The app is **neutral** and belongs to none of them.

## 4. Who it is for

- Competitive PC players: CS2 on FACEIT, VALORANT and similar. They play full screen and talk on voice (TeamSpeak, Discord).
- They glance at the app, often after alt-tabbing out of a game.
- They value performance and hate software that is heavy or could upset an anti-cheat.

## 5. Values and personality

| Value | What it means | How it should feel |
|---|---|---|
| **Invisible cost** | ~0% CPU, ~5 MB RAM, safe next to VAC, FACEIT, Vanguard, EAC and BattlEye | Light, discreet, trustworthy |
| **Honest numbers** | Shows times only once it has learned them; says "learning…" instead of guessing | Precise, technical, sober |
| **Silence until it matters** | Neutral until there is a risk; then one clear signal | Calm, watchful |
| **Neutral across brands** | Serves any peripheral | No colours or shapes of any gaming brand |

Personality: a quiet teammate who only speaks when needed. Not "gamer RGB", not aggressive, not a mascot.

## 6. Request 1: names

- **English,** short (one word, ideally up to 7 letters) and easy to say.
- Should suggest **watching, reserve, energy or the last warning**, without being literal ("BatteryMonitor" is out).
- Must not use or recall existing brands (Logitech, Razer, Corsair, SteelSeries, HyperX).
- Check for obvious conflicts with known apps.
- **Deliver:** 10 to 15 names, each with one line on the idea, plus the top 3 with reasons.

## 7. Request 2: logo concepts

**Required rules**
1. **The 16 px icon comes first.** It must read at 16×16 px in the Windows taskbar, drawn on a pixel grid. The 20, 24 and 32 px versions are drawn separately.
2. **Monochrome by default.** Colour is a signal (risk, charging), never decoration.
3. **One idea in one sentence, one geometric gesture.** The construction must be described by rules: grid, radii, stroke widths, angles.
4. **Risk changes the shape,** for example a dot appears or a level shrinks, as well as the colour.
5. **The system has three parts:** the symbol (tray), the app icon (installer and Start menu) and the wordmark. Each works on its own.
6. **Negative space should mean something.**

**Method references:** Yusaku Kamekura (*Trademarks and Symbols of the World*), Japanese *kamon*, Takenobu Igarashi, Ikko Tanaka. For the system: Microsoft Fluent (icons redrawn per size), Apple SF Symbols, Nothing (colour only as a signal), Teenage Engineering (the information is the brand).

**Not allowed:**
- gradients, glow, neon, 3D, bevels;
- a generic lightning bolt, or a battery with a bolt;
- circuits and hexagons;
- mascots;
- "tech" monograms with no idea;
- Razer green and Logitech blue;
- anything that looks AI-made.

**Deliver, for each concept (3 at least):**
- the name and the story of the concept (3 to 5 sentences);
- the construction on a 64-unit grid;
- the symbol as SVG;
- the 16 px SVG in the normal and the risk state;
- the wordmark: typeface (Google Fonts), case, spacing, lockups, clear space and minimum size.

## 8. Request 3: colour palettes

**Colour roles**

| Role | Use |
|---|---|
| Dark ground | Popup in the Windows dark theme |
| Light ground | Popup in the light theme |
| Text and secondary | Device name, percentages and times |
| Normal level | Battery bars when all is well (neutral, no colour) |
| **Risk** | The only colour that lights the tray icon |
| **Charging** | Only while current flows in |

**Requirements**
- Tied to **energy**, like dashboard lights, a filament, current or embers, but sober.
- Must work in the Windows 11 light and dark themes: give the tone for each ground.
- Text contrast of at least 4.5:1. Risk and charging also differ in lightness, not only in hue.
- Flat colours only.

**Deliver:** 4 to 6 palettes with hex values, roles, contrast ratios and one sentence on the idea of each.

## 9. Technical context (limits on the design)

- Native Windows 11 app, a single .exe using about 5 MB of RAM.
- The tray icon is drawn in code (GDI), at 16 to 32 px depending on display scale.
- The popup follows Windows 11 shapes: 8 px corners, 4 px controls, Segoe UI Variable and tabular figures.
- Brand and interface in English, with translations.
