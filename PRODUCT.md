# Product

<!-- impeccable:product-schema 1 -->

## Platform

desktop: native Windows 11 app, a WPF window plus a tray flyout. This is not one of the schema's values (web | ios | android | adaptive), so it is written out in full.

## Stack

Chosen by the agent, because the brief left it open: C# / WPF on .NET 10 with no NuGet packages (NuGet does not resolve on this machine). The tray icon comes from System.Windows.Forms, which is part of the Windows Desktop runtime. Settings and history are stored as JSON with System.Text.Json.

## Users

People who spend most of the day at a Windows PC (office work, study, programming, remote work), mostly Spanish speakers and also English speakers. They spend hours without looking away from the screen, getting up or drinking water, and they notice it in the evening as dry eyes and a stiff back. They want the PC to remind them, without the reminders getting in the way of their work.

## Product Purpose

Respiro lives in the system tray. It counts active time at the screen and hands out short, specific breaks:

- eyes: the 20-20-20 rule (every 20 minutes, look 6 metres away for 20 seconds);
- body: get up and stretch;
- water;
- posture.

It also includes a focus timer (focus blocks with short and long breaks). It counts as success when, at the end of the day, the person has taken their breaks without feeling interrupted at a bad moment.

## Positioning

It counts only the time you are actually in front of the screen. If you step away, it treats that as a break already taken and resets the counters. It does not interrupt while a full-screen app is in front (presentations, video calls, games), and it respects quiet hours. Each break says exactly what to do and for how long.

## Operating Context

The app is used all day, under very different light: office in the morning, lamp at night. So it follows the system's light or dark theme and language. Most of the time only the tray icon is visible. The main window is opened occasionally, to check the day or adjust reminders.

## Capabilities and Constraints

- Low memory use: windows are created on demand and released when closed.
- No administrator rights: starting with Windows uses the user's own registry key (HKCU\…\Run).
- No system toasts (they would need extra packages), so notices are the app's own windows.
- Languages: Spanish and English, automatic by system language, with a manual override.
- Themes: light, dark and automatic.

## Evidence on Hand

There are no users, testimonials or real data. The history shown in the verification captures is synthetic demo data.

## Product Principles

1. Interrupting is the product, but at a good moment: never in the middle of a presentation or after you have just come back from a break.
2. Every notice says exactly what to do and for how long; there are no generic messages.
3. Skipping or postponing is always one click away, except in strict mode, which the user turns on explicitly.
4. The app stays out of sight: the tray and a widget, not a window that demands attention.

## Accessibility & Inclusion

Text contrast of at least 4.5:1 in both themes, keyboard navigation in the main window, and break notices that use text as well as colour.

_Assumptions (no interview took place, by explicit instruction): the target audience and the 20-20-20 rule as the default reminder._

## Website blocking (merged from Umbral, 2026-12-03)

Respiro also blocks distracting websites in every browser at once through the Windows hosts file, with a browser extension for specific pages and an optional redirect. Turning blocking on is effortless; removing any block costs a typed sentence. This needs administrator rights, so the app runs elevated and starts with Windows through a scheduled task. Self-control, not parental control: the friction is a pause to reconsider, not a security barrier.
