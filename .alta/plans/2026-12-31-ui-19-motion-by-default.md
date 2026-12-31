---
title: "UI 19: motion by default, and never under the hand"
status: in-progress
created: 2026-12-31
summary: Controls move by default, with one global place for speed and times. Scroll bars, sliders and everything else that the hand moves stay instant.
---

# UI 19: motion by default, and never under the hand

Read [the overview](2026-12-29-ui-00-overview.md) and `doc/motion.md` first. This plan comes before [the website](2026-12-29-ui-18-website.md), because its films show the motion.

The owner on 2026-12-31: "For animations, we disabled it previously, but I think we should have them on by default with configurable globals for timing/speed, but for scrollbars/sliders, we should not use animations as they make it sluggish/ slow and it feels not fast/responsive".

On 2026-12-30 the owner had found scroll bars, sliders and splitters slow, and the trail of highlighted rows below a moving pointer disturbing. One switch, `Theme.AnimatesControls`, turned all of it off, also what nobody had complained about. This plan divides the two.

## 1. What moves, and what never does

**The rule:** what the hand holds, points at or scrolls is there in the next frame. What appears, leaves or changes its state because of a finished action may take a moment to get there.

| Never moves by itself | Moves by default |
| :--- | :--- |
| Scroll bars, the wheel, pages, keys that scroll, `ScrollIntoView()` | Menus, popups, hints, lists of a `Select`: open and close |
| Sliders, splitters, a number that is dragged, the width of a column | Dialogs and toasts |
| A drag of anything: it is exactly below the pointer | The thumb of a switch, a check mark, the mark of segments and of the open tab |
| The start of a hover and of a press | The end of a hover on a control that stands alone, such as a button |
| **Both ends of a hover on what stands in a row**: items of lists, trees, grids, menus, tabs, the side bar. No trail | `Collapsible` and `Accordion` |
| The caret, typed text, a selection | Another theme, skin or accent |
| Rows of data that change by themselves, such as a list of processes | Tabs and panes that make room ([plan 20](2026-12-31-ui-20-docking.md)) |
| The content while a window gets another size | |

- **An app that wants a soft wheel** says it for scrolling alone. This choice is off by default.
- **A new control** says in its page and in its tests on which side of the table it is.

**What makes motion feel fast**

- The state changes at once, and so do focus, input and what a screen reader says. A menu that still opens takes a key and a click.
- The first frame after the action already shows a change that a person sees.
- A new action on the way starts from what is seen, with its speed. Nobody waits for an end.
- Nothing takes longer than a quarter of a second at normal speed. What closes is faster than what opens.

## 2. One place for speed and times

An app sets it once for all its windows, themes and parts:

```text
app.Motions = app.Motions with { Speed = 1.5 };          // Everything 1.5 times as fast
app.Motions = app.Motions with { Open = Motion.Grace };  // Only what opens
app.Motions = MotionSettings.None;                       // Nothing moves by itself
```

- **`MotionSettings`** has a speed, and a time with its bounce for each purpose: a state that ends, a part that glides, what opens, what closes, a dialog, another theme, what makes room, scrolling (none).
- **There is one number for the speed:** `MotionSettings.Speed`.
- **`Theme.AnimatesControls` goes**, with its docs and tests. There is no release yet, so nothing is kept beside the new way. It had to be said for the light and the dark theme, which a global setting ends.
- **`Application.ReducesMotion` stays what it is:** the wish of the person, from the system. It wins over all of this.
- **A control in a part of a window** that must stay calm, such as a dense table, can say so. Only build this when one of the samples needs it.
- The controls read the purpose, never a time of their own. The analyzers or a test find a renderer with a fixed time.

### Decided while building

- **`Speed` replaces `Theme.Tempo`.** A speed of 1.5 says what it does, beats per minute need a table. It counts for everything in the app: the controls, the app's own `Motion`s and what repeats. The time to read a toast (4 s), the delay of a spinner (250 ms) and the caret, which blinks as the system says, stay as they are.
- **The settings are for the whole app.** No sample needed a calm part of a window, so there is no way to say it.
- **The default times:** a dialog and what makes room take 188 ms. What opens, glides, ends a state or changes the look takes 125 ms, what closes 63 ms, scrolling none.
- **What opens is opaque and complete in its first frame, and only moves.** The first film showed two texts over each other while a menu faded in.
- **Another layout is there at once** (density, text size, direction, a skin with other sizes). Only colors fade, because they stay at their place.
- **Making room:** the layout is the new one at once, and only the pictures glide. The first frame shows a quarter of the way. Closing takes the time of `Glide`, because it must be faster than opening.
- **Rows of data and an expanded tree are at their place at once.** An app that wants rows to glide gives the list a `RowMotion`.
- **Quiet buttons and tools do not fade.** They stand in bars, side bars and rows, where a fade is the trail that the owner did not want. `Control.FadingStates` is 0 by default, so a new control has no trail either.
- **The mark of segments glides by its left edge** and stays in its control on each way.
- **Fixed times** are allowed only in the files that `FixedTimeTests` lists, each for something that repeats or that the app chooses.

## 3. Tests of apps

- An app in `XenoAtom.UI.Testing` stays easy to test: a click, and then the end result. Nothing moves there unless the test asks for it with `TestOptions.HasMotion`, so a person who writes a test does not have to know.
- The compared pictures show the end. For the motions themselves there is one strip of pictures for each purpose, at fixed moments.

## Steps

- [x] A. The table of section 1 as code: each place that asks for a motion today gets its purpose, scrolling its own that is off. A film of the Gallery before and after.
- [x] B. `MotionSettings`, one number for the speed, `AnimatesControls` gone. The Gallery changes speed and times while it runs.
- [ ] C. On by default, all samples, the template, the inspector and `samples/Windows` looked at in a film. What disturbs in daily use gets shorter or goes.
- [ ] D. The first frame: a test for each control says that the frame after the action already differs, with motion as without.
- [x] E. Docs: `motion.md` begins with what moves by default and how to change it. `looks.md`, `scrolling.md`, `new-control.md`, `skills/`, rule 1 of the overview, `artifacts/timbre/`.

## Done when

- The table is true for each control of the Gallery, by a test and by a film that somebody has looked at.
- Input to first change takes as many frames as without motion.
- In the steady state of a motion nothing is allocated, and at rest no frame is drawn.
- A person with less motion in the system sees none of it.
- *A person:* use the Gallery, Files and Editor for ten minutes with a mouse and with a trackpad. Nothing feels slow.
