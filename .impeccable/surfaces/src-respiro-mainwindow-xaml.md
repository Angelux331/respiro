---
version: 1
slug: "src-respiro-mainwindow-xaml"
primary_target: "src/Respiro/MainWindow.xaml"
related_targets: []
---

## Scope

Respiro main window (Hoy / Recordatorios / Ajustes), tray flyout widget, break overlay and nudge card. Mode: Operate. Platform: native Windows desktop (WPF); light, dark and auto themes; Spanish/English.

## Audience and job

Desk workers who forget to rest. Job: see at a glance when the next break comes, start a focus block, tune reminders, then forget the app exists.

## Direction contract

THESIS: Your reminders are swimming lanes in a municipal pool. Each lane runs from the last break to the wall, which is the next break, and a marker swims along it in real time. This replaces the category default (a wellness card grid with progress rings in sage green).

OWN-WORLD: Indoor-pool materials. Glazed tile white ground with faint grout lines. Pool-line navy for the shell rail and ink. Lane-float red and lemon yellow as state accents (red means due now, yellow means next up). Water aqua only for lane fill. The night pool (deep navy water, lit aqua) is the dark theme. Numerals and headings use Bahnschrift, the DIN-like signage face of depth markers. Body text uses Segoe UI Variable. Rules are 1px.

STORY: The user opens Respiro and sees which lane reaches the wall first and how long is left, starts a focus block on the pace clock, and trusts the app to wait while they are away or presenting.

FIRST VIEWPORT: A navy rail on the left with the wordmark and three destinations. Hoy: the lanes block dominates the top, with lane numbers in tile chips on the left, rope separators of alternating floats, the swimmer marker and the countdown right-aligned at the wall. Below it on the left is the focus pace clock with big Bahnschrift digits and Start; on the right are the day's figures and a 7-day bar history.

FORM: swimming-pool lanes and pace clock, position 6 of my ordered list (1 departure board, 2 window blinds, 3 sun path, 4 tear-off calendar, 5 tide table, 6 pool lanes and pace clock, 7 hourglass). seed: ec4f60ef439f4cbe5b37fea261153a82 reference (seed reference not printed separately; key shown by concept-seed).
Raises from declined challengers:
- j-card: every running time is right-aligned in tabular figures.
- streaming wall: the next-due lane leads and the others go quiet.
- centre rail: hairline 1px rules and few tonal values.
- zoo map: one dominant region per screen.
- timetable rack: three type sizes at most per view.
- darkroom: states are marked without colour too (struck lane = off, dotted marker = postponed).

FINISH: unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance

## Signature moments

- The lanes on Hoy, mirrored as a mini-lane in the tray flyout.
- The break overlay as a water level that rises and falls with the breath (4 s in, 4 s out) behind the countdown.

## Superseded (2026-12-04)

The pool direction above was replaced by **Boreal** (Aurora + Grafito), chosen by the user from `docs/propuestas/`. `DESIGN.md` now describes Boreal; this file is kept as the record of the first build.
