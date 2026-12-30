---
title: "UI 11: screen readers"
status: in-progress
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

- [x] `XenoAtom.Interop.accesskit` in the repository XenoAtom.Interop, made by its generator from the C header. Version 1.0.0 is on nuget.org.
- [x] The native files come from one official release (D4), with their hashes and licenses. Version 0.24.0 has x64 for the three systems, and Arm for Windows and macOS. Linux on Arm and Linux with musl (Alpine) are missing: `accesskit.TryLoad()` returns `false` there, and the app runs without a screen reader.
- [ ] Version 1.1.0 has files of our own for `linux-arm64`, `linux-musl-x64` and `linux-musl-arm64` (D6). A child session makes it, on the branch `accesskit-linux` of XenoAtom.Interop. The bridge starts with 1.0.0 and moves to 1.1.0 when that is published.
- [x] Write down the size: an app without the package has none of it.
- [ ] By a person: the tests on Windows have not run. Start the workflow `ci_test_accesskit` of XenoAtom.Interop, which has only `workflow_dispatch`. It also runs them on macOS.
- [ ] Nice to have, by the user: ask the AccessKit project for these three files in its releases. Then we have nothing to build.

Decisions:

- **One package for all systems**, with 2.3 MB. An app that is published for one system gets only its file: 0.8 MB on macOS, 0.4 MB on Windows, 2 MB on Linux. A package for each system would only save space on the computer of a developer.
- **The native files are in the repository**, with the hash of the release and of each file, so a build needs no download.
- **The file for Linux is stripped** with `strip --strip-unneeded`: 23.6 MB of the release are debug information. The loaded sections are the same as in the release.

Tested: on macOS (Arm) with a real adapter, on Linux x64 in an emulation without a reader, on Linux on Arm that the library is missing. Not tested: Windows, and macOS on x64.

## 2. Only what has changed

While nobody listens, there is no per-reader tree. When a screen reader comes, each visual with a role gets one more run: it describes the visual, and runs again when a name, a value or a state that it has read is another one. So the engine finds the changes, as it does for drawing.

- [x] `SemanticUpdates` in `XenoAtom.UI.Inspection`: after a frame, the nodes that differ, the ones that are gone, and the focus. For another order or a removal, the parent's whole list of children comes again. The ids are the numbers of the visuals, and the focus is always a node of the tree.
- [x] [Plan 8](2026-12-29-ui-08-agents.md): `ui_wait` listens to them. A reader that comes back, or has missed an update, gets the whole tree again.
- [x] Test: after each random action, the first tree with all updates equals a new snapshot. It is in `Explore`, so each control and each app has this test.

Decisions:

- **`AppInspector.Semantics.Listen(update => …)`** gives the whole tree at once, and then one update for each window in which something has changed, at the end of a turn.
- **`SnapshotBuilder` makes the tree for both.** For updates it takes the descriptions that the runs keep. So the rules for names, labels and secrets are there once.
- **A place is one in the node around it, at the end of a motion.** A panel that moves is one node. When a list scrolls, each item that is directly in it is a node of the update, and what is in the items is not.
- **A `Describe` that fails is a secret group.** The app hears of the exception and goes on.
- **The comparison after an action stays with two snapshots.** The first `Listen` has to make a run for each visual, and an action needs only one comparison. `ui_wait` looks after each turn, and gains. Measured with 2,403 visuals on an Apple M4 Pro:

| | Time | Allocated |
| :--- | ---: | ---: |
| A snapshot | 0.40 ms | 1.1 MB |
| `Listen`, and stop | 3.9 ms | 4.5 MB |
| One text changes, nobody listens | 0.14 ms | 69 bytes |
| One text changes, with a reader | 0.47 ms | 55 KB |
| One text changes, and a snapshot | 0.93 ms | 1.1 MB |

An app at rest allocates nothing with a reader. The native `Counter` has 12,430,936 bytes with this and without it.

The place of a radio button in its group, and whether a scroll viewer takes the keyboard, did not follow a change of the visuals. Both do now, and have a test.

## 3. The bridge

```csharp
Application.Run(Desktop.Vulkan.WithScreenReaders(), CreateWindow);
```

- [x] What a window gives to a bridge, without AccessKit: `IWindowPlatform.UseScreenReaders`, `IScreenReaderBridge` and `IWindowSemantics` in `XenoAtom.UI.Hosting`, and `Window.Announce`. The platforms of SDL and of the tests have it.
- [ ] An adapter for each window. It is made while the window is still hidden, and ends before SDL destroys the window. The window thread owns it on Windows and macOS. On Linux it must be told when the window gets or loses the focus.
- [ ] A call of the reader that needs an answer gets it from the last tree, and never waits for the app.
- [ ] Actions come on any thread, go to the UI thread, and are marked as from a program.
- [ ] Map roles, states and actions both ways where supported. Test fallbacks and `Click` on toggle controls. Convert units and origin in the adapter, never in the app.
- [ ] Text fields: lines, words, caret, selection, so that a reader follows while a person types. A secret field says only the number of characters.
- [ ] Plan 13 adds virtual positions ("3 of 100,000"), scrolling to unrealized items and table headers. Test the mapping with fixtures now.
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
- [ ] Repeat activation and teardown 100 times. Live callbacks, handles and runs return to baseline. Check late actions after close.

## Ends when

The ten tasks work on three systems.
