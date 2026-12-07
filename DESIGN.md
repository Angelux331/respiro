---
name: Respiro
description: A tray app for screen breaks, drawn as a graphite console with polar light (Boreal).
colors:
  ground: "#F6F7F9"
  surface: "#FFFFFF"
  sunken: "#EEF1F4"
  line: "#E1E4E8"
  line-strong: "#C9CED6"
  ink: "#1F2328"
  ink-soft: "#59636E"
  ink-faint: "#68717C"
  rail: "#F0F2F5"
  rail-ink: "#1F2328"
  rail-active: "#E1E4E8"
  accent: "#1F2328"
  accent-ink: "#FFFFFF"
  signal: "#10B981"
  signal-soft: "#BFEBDA"
  next: "#0284C7"
  lime: "#84CC16"
  due: "#D1185A"
  seg-on: "#FFFFFF"
  ground-dark: "#0D0F12"
  surface-dark: "#121418"
  sunken-dark: "#181B20"
  line-dark: "#262A31"
  ink-dark: "#E6E8EB"
  ink-soft-dark: "#9BA1AA"
  rail-dark: "#0A0B0E"
  accent-dark: "#3DF5B0"
  accent-ink-dark: "#03140D"
  signal-dark: "#3DF5B0"
  signal-soft-dark: "#1D4A3C"
  next-dark: "#38C8FF"
  lime-dark: "#B6F36A"
  due-dark: "#FF5C8A"
  seg-on-dark: "#262A31"
typography:
  title:
    fontFamily: "Segoe UI"
    fontSize: "26px"
    fontWeight: 600
  numeral-hero:
    fontFamily: "JetBrains Mono"
    fontSize: "44px"
    fontWeight: 600
  numeral:
    fontFamily: "JetBrains Mono"
    fontSize: "17px"
    fontWeight: 600
  panel-heading:
    fontFamily: "JetBrains Mono"
    fontSize: "12.5px"
    fontWeight: 600
  heading:
    fontFamily: "Segoe UI"
    fontSize: "15px"
    fontWeight: 600
  body:
    fontFamily: "Segoe UI"
    fontSize: "13px"
    fontWeight: 400
  label:
    fontFamily: "Segoe UI"
    fontSize: "12px"
    fontWeight: 400
rounded:
  xs: "4px"
  sm: "5px"
  md: "6px"
  lg: "8px"
spacing:
  xs: "6px"
  sm: "12px"
  md: "16px"
  lg: "20px"
  page: "36px"
components:
  button-primary:
    backgroundColor: "{colors.accent}"
    textColor: "{colors.accent-ink}"
    rounded: "{rounded.sm}"
    height: "34px"
    padding: "0 16px"
  button-secondary:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.ink}"
    rounded: "{rounded.sm}"
    height: "34px"
  button-danger:
    backgroundColor: "transparent"
    textColor: "{colors.due}"
    rounded: "{rounded.sm}"
    height: "34px"
  panel:
    backgroundColor: "{colors.surface}"
    rounded: "{rounded.md}"
    padding: "16px 20px"
  switch-on:
    backgroundColor: "{colors.accent}"
    size: "42x22"
  segment-on:
    backgroundColor: "{colors.seg-on}"
    textColor: "{colors.ink}"
    rounded: "{rounded.xs}"
---

# Design System: Respiro (Boreal)

The source of truth is `src/Respiro/UI/Light.xaml`, `Dark.xaml` and `Styles.xaml`. Keys with a `-dark` suffix are the dark-theme values of the same token. The token schema has no slot for themes, so they are recorded this way.

Boreal replaced the earlier "indoor pool" design. It combines two directions from `docs/propuestas/`: **Grafito** supplies the structure and **Aurora** supplies the light.

## Overview

Respiro is a working tool (Operate mode). The design lends it four things and nothing else: a graphite palette, console type, a dense layout and one signature move.

- **The light thread with a ruler.** Each reminder is a continuous bar.
  - It fills from the last break towards the next and ends in a head of light.
  - The head's halo, and a soft glow along the fill, grow as the break gets closer.
  - Underneath, a ruler has a tick every 5 minutes of the interval (every 10 minutes past an hour).
  - There are no decorative lines above the bar.
- **The rest of the interface is standard.** Navigation, controls and layout follow normal Windows app conventions.
- **Dark theme.** Graphite at night with polar light. The light theme is the same console by day.

## Colors

### Shell

Graphite and ink, separated by 1 px lines (`line`) instead of shadows.

- The sidebar (`rail`) is one step off the ground, with a 1 px seam on its right edge.
- Primary buttons and switches use `accent`:
  - light theme: ink on white;
  - dark theme: aurora green.

### Signal (the only colour with meaning)

- **Aurora green** (`signal`): a lane's progress, the focus ring, today's bar in the week, and the breath bar.
- **Cyan** (`next`): the lane of the next break, and the focus ring's gradient.
- **Lime** (`lime`): only in the break curtains.
- **Pink** (`due`): a break is due now. Also the quit button's text, which is a destructive action.

### Accent (Windows or custom)

The signal does not have to be green.

**Ajustes → Apariencia → Color** offers three options:
- **Boreal:** the palette above.
- **De Windows:** the DWM accent colour, followed live.
- **Personalizado:** a swatch or a hex code.

`Theme.Recolour` derives everything from that one colour:
- **Dark theme:**
  - the signal is clamped to HSL lightness 0.58–0.72;
  - next is the hue +38° at 0.62;
  - lime is the hue −40°;
  - the soft tint is 28% over the ground;
  - the accent (primary button, switches) is the signal, and its ink is dark or white by luminance.
- **Light theme:**
  - the signal is clamped to 0.36–0.48;
  - signal-strong is darkened until it reaches 4.5:1 on white;
  - next is darkened until it reaches 3:1;
  - the soft tint is 25% over white;
  - the primary button stays ink.
- **Tray icon:** it takes the dark-theme signal, because it is drawn on graphite.
- **Due pink is never recoloured.**

### Named rules

- **Colour in quarantine.** Light never spreads to backgrounds, the sidebar or panels. It lives only in lanes, the focus ring, the week bars and the breaks. In the light theme the primary button is ink, so colour keeps meaning only "almost time".
- **State without colour.** Every state also has a mark that doesn't depend on colour:
  - off: dashed line, with no fill or head;
  - snoozed: dotted head and a half-strength fill;
  - due: full bar plus the text «Ahora» or «En espera».
- **Destructive actions apart.** «Salir» in the flyout is outlined in `due` and sits alone on the right.

## Typography

- **Segoe UI** for titles and text, as a native Windows app.
- **JetBrains Mono** (SemiBold) for every figure and for panel headings: countdowns, lane times, steppers, the week's values.
  - Its fixed-width digits stop countdowns from jumping.
  - It is embedded in the app (`src/Respiro/Assets/Fonts`, SIL Open Font License 1.1). The licence ships beside the build in `app\licenses\JetBrainsMono-OFL.txt`.
  - Inter, used for text in the mockups, was left out: Segoe UI is the native face and very close to it.

| Role | Face | Size |
|---|---|---|
| Page title | Segoe UI Semibold | 26 |
| Panel headings | JetBrains Mono SemiBold | 12.5, `ink-soft` |
| Focus countdown | JetBrains Mono SemiBold | 44 |
| Break countdown | JetBrains Mono SemiBold | 96 (full screen) / 44 (card) |
| Lane times | JetBrains Mono SemiBold | 17, right-aligned |
| Day figures | JetBrains Mono SemiBold | 19 |
| Body | Segoe UI | 13 |
| Labels | Segoe UI | 12 |

## Layout

- **Window.** 224 px sidebar plus content. The default is 1040×820, capped to the work area; the minimum is 880×600.
- **Caption band.** 36 px, so scrolled content never runs under the window buttons.
- **Pages.** 36 px side margins, panels 16 px apart.
- **Today.** Lanes panel across the full width (rows separated by 1 px lines), then Focus (1.18 share) and Your day (1 share), then the week.
- **Flyout.** 344 px wide, bottom right of the work area.

## Elevation & Depth

- Panels are flat, with a 1 px `line` border and no shadow.
- Only floating cards (flyout, break card, nudge) and menus cast a shadow: blur 22, 6 px drop, 28% black.
- The full-screen break is opaque.
  - Its console panel is the surface at 90% over the curtains.
  - The curtains are a half-resolution bitmap cache scaled with the breath, so the animation is a GPU stretch.

## Shapes

- Radius:
  - 4 for segments;
  - 5 for buttons, steppers and nav items;
  - 6 for panels and the break panel;
  - 8 for floating cards.
- Reminder icons are line drawings in a single 1.6 stroke (`Glyphs` in `Controls.cs`), inside 1 px outlined squares.
- System glyphs come from Segoe Fluent Icons.
- **App icon.** A graphite tile with a ring that fills from cyan to green and ends in a point of light, like the focus clock. It is the mark in the window, the shortcut, the flyout and the browser extension, and it belongs to a family with the file explorer (a folder) and the photo viewer (a frame), which share the tile, the line weight and the light.
- **Tray icon.** The same ring, live: it fills as the next break approaches (cyan to green, or the custom accent), turns pink and closes when a break is due, and turns grey with a pause sign when the reminders are paused. Both are drawn by `Core/IconPainter.cs` (`Render` for the tray, `RenderMark` for the app icon, which also generates the `.ico`).

## Components

- **Buttons.**
  - Primary: ink in light, aurora green in dark.
  - Secondary: surface with a `line-strong` border.
  - Ghost: text only.
  - Danger: `due` text on a 1 px outline.
- **Switch.** 42×22, the knob slides in 140 ms ease-out.
- **Segmented control.** A sunken track; the selected item is `seg-on` with a small shadow.
- **Stepper.** `[− value +]` with a JetBrains Mono value, used for every number instead of sliders.
- **LaneTrack.** The light thread with a ruler, drawn in `OnRender`. It has a `Compact` mode for the flyout, with no ruler.
- **PaceClock.** The focus ring:
  - a 6 px track, with quarter ticks;
  - an arc with a cyan-to-green gradient and a faint halo;
  - drawn at 55% when focus is not running.
- **Breaks.**
  - Three curtains of light (green, cyan, lime) with a fine stripe texture.
  - The curtains rise and fall with the breath: 4 s in, 4 s out, sine.
  - A breath bar under the countdown follows the same timing.
  - Everything stays still when Windows asks for reduced animation.

## Website blocking (merged from Umbral)

The blocker uses the same Boreal grammar; nothing here adds a new colour or shape.

- **Bloqueo page.**
  - A hero panel shows the state title and the **real hosts lines** in `F.Mono`. The blocked domains glow `signal-strong`, and they are struck through and faint when blocking is off.
  - The big switch (the standard switch at 1.6×) sits alone in its own column, behind a 1 px seam.
  - Below come the figures: count, since and autostart, split by seams.
  - Then the add field (`Field` style), and the lists of your domains, specific pages (with the extension status and guide) and defaults. Rows are separated by 1 px lines.
- **Site rows.** Each row has:
  - the site's favicon, or its initial in a sunken square;
  - the name in Segoe UI Semibold and the domain in `F.Mono`;
  - a switch, then edit and remove, set apart. Remove turns `due` on hover.
- **Unlock sentence.** A modal card on a 70% black layer:
  - the sentence is shown in a sunken box;
  - a 2 px progress line fills green letter by letter and turns `due` on a wrong letter;
  - «Mantener bloqueado» is the primary button, and «Desbloquear» is `Btn.Danger`, isolated on the right.
- **Flyout.** It gains a blocking row (label, state, switch) and a link that unfolds the site list (max 210 px, scrolls).
- **Sidebar status.** It gains a second line for blocking: green dot when on, grey when off.
- **Field.** Sunken fill and a 1 px line border, radius 5. Its placeholder comes from `Tag`. The border is `line-strong` on hover and `focus-ring` with keyboard focus.
- **Btn.Link.** `next` text and no fill, with a sunken fill on hover. Used for «Cómo instalarla», «Restaurar predeterminados» and «Ver sitios».
- **Blocked page (browser extension).** Same tokens as the app: graphite card, 1 px seam, the URL struck through in `F.Mono`, and the primary button in `accent`.
## Do's and Don'ts

- Do keep any new surface on standard controls. Boreal lends only palette, type, density and the light thread.
- Do ask for the unlock sentence before anything that removes a block; never before adding one.
- Do put every number in `F.Mono`.
- Don't use colour outside lanes, the focus ring, the week bars and the breaks.
- Don't draw lines, sparks or curtains above the lane bars.
- Don't use pink for anything that isn't "due now" or a destructive action.
- Don't put a label (eyebrow) above headings.
- Don't let colour be the only signal of a state.
