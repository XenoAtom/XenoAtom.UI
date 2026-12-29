---
title: "UI 11: screen readers"
status: draft
created: 2026-12-29
summary: A bridge from the semantic tree to the screen readers of Windows, macOS and Linux through AccessKit, in a package of its own. It works when somebody listens and costs nothing otherwise.
---

# UI 11: screen readers

Read [the overview](2026-12-29-ui-00-overview.md) first. This plan needs [plan 1](2026-12-29-ui-01-inspection.md), and controls of [plan 10](2026-12-29-ui-10-controls.md) to try it with. It can start with a button and a field.

```mermaid
flowchart LR
    S["Semantic tree"] -- "what has changed" --> A["XenoAtom.UI.AccessKit"]
    A --> W["Windows<br/>UI Automation"] --> N["Narrator, NVDA"]
    A --> M["macOS<br/>NSAccessibility"] --> V["VoiceOver"]
    A --> L["Linux<br/>AT-SPI over D-Bus"] --> O["Orca"]
    N & V & O -- "actions, on any thread" --> S
```

[AccessKit](https://github.com/AccessKit/accesskit-c) has one C interface for the three systems. There is no official binding for .NET.

## 1. The binding

- [ ] `XenoAtom.Interop.accesskit` in the repository XenoAtom.Interop, made by its generator from the C headers.
- [ ] The native files come from the official releases (D4), with their licenses, for x64 and Arm on three systems. Write down the size: an app without the package has none of it.

## 2. Only what has changed

While nobody listens, there is no tree. When a screen reader comes, each visual with a role gets one more run: it describes the visual, and runs again when a name, a value or a state that it has read is another one. So the engine finds the changes, as it does for drawing.

- [ ] `SemanticUpdates` in `XenoAtom.UI.Inspection`: after a frame, the nodes that differ, the ones that are gone, and the focus. Scrolling changes the bounds of one node, not of all.
- [ ] `ui_wait` and the tree after an action of [plan 8](2026-12-29-ui-08-agents.md) use the same source.
- [ ] Test: after each random action, the first tree with all updates equals a new snapshot.

## 3. The bridge

```csharp
Application.Run(Desktop.Vulkan.WithScreenReaders(), CreateWindow);
```

- [ ] An adapter for each window. The window thread owns it on Windows and macOS. A call of the reader that needs an answer gets it from the last tree, and never waits for the app.
- [ ] Actions come on any thread, go to the UI thread, and are marked as from a program.
- [ ] Roles, states and actions: a table with a test that each one has its counterpart.
- [ ] Text fields: lines, words, caret, selection, so that a reader follows while a person types. A secret field says only the number of characters.
- [ ] Lists: "3 of 100,000", also for rows without a visual. Tables: the headers of a cell.
- [ ] `Announce("Saved")` for what happens elsewhere. Toasts and errors of a field use it.
- [ ] Popups, as a layer and as a window.

## 4. By a person

A machine can test the tree, not whether it makes sense.

- [ ] A list of ten tasks: change the host name, find an error in a form, choose from a list, answer a dialog, and so on.
- [ ] Each task without looking at the screen: Narrator and NVDA on Windows, VoiceOver on macOS, Orca on GNOME. Write what was said into this plan, and fix what a person did not understand.
- [ ] High contrast, text at 200 %, a switch device that only has "next" and "press".

Melody gets its own screen reader later. It reads the same updates, as values, over a contract.

## Tests

- [ ] On Windows a client of UI Automation, on macOS one of the accessibility API and on Linux one of AT-SPI find, read and press a button of a real window. In CI where the machine allows it.
- [ ] A reader that comes and goes 100 times: no memory stays, and no run.

## Ends when

The ten tasks work on three systems.
