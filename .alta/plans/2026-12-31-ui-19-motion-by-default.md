---
title: "UI 19: motion by default, and never under the hand"
status: done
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
| A drag of anything: it is exactly below the pointer | The thumb of a switch, a check mark, the mark of segments |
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
- **Making room:** the layout is the new one at once, and only the pictures glide. The first frame shows a quarter of the way. Closing takes the time of `Glide`, or that of `Room` when this is shorter, because it must be faster than opening.
- **Rows of data and an expanded tree are at their place at once.** An app that wants rows to glide gives the list a `RowMotion`.
- **Quiet buttons and tools do not fade.** They stand in bars, side bars and rows, where a fade is the trail that the owner did not want. `Control.FadingStates` is 0 by default, so a new control has no trail either.
- **The mark of segments glides by its left edge** and stays in its control on each way.
- **The open tab is there at once.** Its face goes over into the page below it, and the page changes at once. A face that comes later would be a delay.
- **The pointer uses a control where it is seen**, for the hit and for the place in the control. What the hand holds counts its way from the layout, so nothing changes under a hand that rests while something above it opens.
- **What makes room starts with a quarter of the way added**, also when something else is still on its way. So everything that moves for one reason stays together. Something that turns around has no such step, it goes on from what is seen.
- **Another size of the window moves nothing, and a way that has not ended goes along.** To end it there would be a jump.
- **Another direction ends the fade of a look,** and puts each part at its place.
- **`Speed` goes from 0.01 to 100.** Beyond that the blink of the caret had no length, and what repeats asked for frames without moving.
- **A menu does not go on from the tooltip of its button.** Only the same kind of layer at the same side goes on from the last picture of the one before.
- **Fixed times** are allowed only in the files that `FixedTimeTests` lists, each for something that repeats or that the app chooses.

### The reviews

Two reviews of `9d4e049e`, by astra and by neon. Both found the wrong place of a press on something that moves, the crash of the caret at extreme speeds, the mark of segments outside of its control, two scroll viewers of which only one was remembered, and an old layout that still faded after a change of the direction. All that could be shown with a test is repaired: `PointerOnTheWayTests`, `MotionMeetsChangeTests`. Not taken, with the reason:

- *A room of 300 units still needs frames after 250 ms.* What is left is less than a third of a pixel.
- *Colors and any layout that change in one frame fade over each other.* Only a change of the direction, the density or the sizes ends the fade. In an app something small changes its place all the time, and then a new theme would hardly ever fade.
- *A picture without secrets records a control again and can touch its motion.* It writes the same values, so no way changes. A test could not show a fault.
- *A split button, a tab and a switch of Timbre do not fade the end of a hover.* They are there at once, which is never wrong.
- *`FirstFrameTests` measures the whole picture, and `RoomTests` ends with `FinishMotion`.* The strips and `MotionMeetsChangeTests` measure the moving part itself.
- *`FixedTimeTests` misses `new(TimeSpan…)` as an argument.* The two places that have it are no motion of a control, and a rule for it would find each other type too.

### Measured

- **The size.** The native `Counter` for macOS on Arm has 7,774,536 bytes in `53cd19eb`, the last `main` before the motion, and 7,791,160 bytes in `5b6547ca`, which has the whole part: 16 KB more, one page of the file.
- **Allocations.** The frames of each motion allocate nothing. A test for each kind says so.
- **The random run.** 5,000 actions took 45 s of processor time before the motion and 47 s with it. 100,000 actions on the joined `main` (`74d6f3c6`) found one fault in 500 lives, and it is not of the motion: Ctrl+Tab opens the list of a `DockView` that is scrolled out of sight. There is a task for it.
- **Real windows.** All 13 runs of the checks passed on `74d6f3c6` in a container: X11 and Wayland, each with Vulkan by software and with the CPU.

## 3. Tests of apps

- An app in `XenoAtom.UI.Testing` stays easy to test: a click, and then the end result. Nothing moves there unless the test asks for it with `TestOptions.HasMotion`, so a person who writes a test does not have to know.
- The compared pictures show the end. For the motions themselves there is one strip of pictures for each purpose, at fixed moments.

## Steps

- [x] A. The table of section 1 as code: each place that asks for a motion today gets its purpose, scrolling its own that is off. A film of the Gallery before and after.
- [x] B. `MotionSettings`, one number for the speed, `AnimatesControls` gone. The Gallery changes speed and times while it runs.
- [x] C. On by default, all samples, the template, the inspector and `samples/Windows` looked at in a film. What disturbs in daily use gets shorter or goes.
- [x] D. The first frame: a test for each control says that the frame after the action already differs, with motion as without.
- [x] E. Docs: `motion.md` begins with what moves by default and how to change it. `looks.md`, `scrolling.md`, `new-control.md`, `skills/`, rule 1 of the overview, `artifacts/timbre/`.
- [ ] F. *Only a person can do this:* use the Gallery, Files and Editor for ten minutes with a mouse and with a trackpad, on macOS and on Windows. Nothing feels slow. Nobody has tried the motion on Windows yet. Try there too that "Animation effects" in the settings for accessibility turns it off, also while the app runs.

## Done when

- The table is true for each control of the Gallery, by a test and by a film that somebody has looked at.
- Input to first change takes as many frames as without motion.
- In the steady state of a motion nothing is allocated, and at rest no frame is drawn.
- A person with less motion in the system sees none of it.
- Step F: a person finds nothing slow.
