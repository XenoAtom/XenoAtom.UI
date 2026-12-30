---
title: "Make the gallery usable with text at 200 %"
kind: problem
status: pending
created: 2026-12-30
summary: "With a text scale of 2 the look panel and the knobs of the gallery cut off their segmented controls, so Tab gives the keyboard to a button that nobody can see."
---

## Why

`XAUI_RANDOM=8000,9 dotnet test XenoAtom.UI.Tests -c Release --filter "Name~Page_CanBeUsedAtRandom"` fails for the pages `Colors` (seed 90028, 6 actions) and `Button` (seed 90038, 8 actions): "Tab has given the keyboard to Button, and nobody can see it". The settings of the system have `TextScale = 2`. In the look panel the choice `Touch` of "Density" lies beyond the edge, and in a window of 420 pixels the choice `Danger` of the knob "Kind" does.

## What to do

Let a segmented control that does not fit wrap, scroll or become a `Select` in the look panel and in the knobs. Then run the random test again.

## Where

`samples/Gallery/Shell/LookPanel.cs`, `samples/Gallery/Shell/Knob.cs`, `samples/Gallery/Shell/PageView.cs`
