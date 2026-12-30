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

- [x] `XenoAtom.Interop.accesskit` in the repository XenoAtom.Interop, made by its generator from the C header. Version 1.1.0 is on nuget.org.
- [x] The native files come from one official release (D4), with their hashes and licenses. Version 0.24.0 has x64 for the three systems, and Arm for Windows and macOS.
- [x] Version 1.1.0 has files of our own for `linux-arm64`, `linux-musl-x64` and `linux-musl-arm64` (D6), from the source of the same release. The official file for `linux-x64` needs glibc 2.34. Where a file cannot be loaded, `accesskit.TryLoad()` returns `false`, and the app runs without a screen reader.
- [x] Write down the size: an app without the package has none of it.
- [ ] By a person: the tests on Windows have not run. Start the workflow `ci_test_accesskit` of XenoAtom.Interop, which has only `workflow_dispatch`. It also runs them on macOS.
- [ ] Nice to have, by the user: ask the AccessKit project for these three files in its releases. Then we have nothing to build.

Decisions:

- **One package for all systems**, with 4.9 MB. An app that is published for one system gets only its file: 0.8 MB on macOS, 0.4 MB on Windows, 2 MB on Linux. A package for each system would only save space on the computer of a developer.
- **The native files are in the repository**, with the hash of the release and of each file, so a build needs no download.
- **The file for Linux is stripped** with `strip --strip-unneeded`: 23.6 MB of the release are debug information. The loaded sections are the same as in the release.

Tested: on macOS (Arm) with a real adapter, on Linux on Arm (Ubuntu, Alpine) and on Alpine x64 in an emulation with a client of AT-SPI. Not tested: Windows, macOS on x64, and a real computer with x64.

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
- [x] An adapter for each window. It is made while the window is still hidden, and ends before SDL destroys the window. The window thread owns it on Windows and macOS. On Linux it is told when the window gets or loses the focus.
- [x] A call of the reader that needs an answer gets it from the last tree, and never waits for the app.
- [x] Actions come on any thread, go to the UI thread, and are marked as from a program.
- [x] Roles, states and actions both ways. The adapter has the units and the origin, never the app.
- [x] Text fields: lines, words, caret, selection. A secret field says only the number of characters.
- [x] The place in a list ("3 of 100,000"), tested with fixtures. [Plan 13](2026-12-29-ui-13-data.md) tries it with real lists, trees and tables, and scrolls to items without a visual.
- [x] `Semantics.ActiveItem` of plan 13, the current row of a list that keeps the keyboard, is the active descendant of AccessKit. Tried with Orca and the list of the gallery (100,000 rows, X11, Arm): Down, End, Page Up, Home and letters say the row, and "where am I" says "2 of 100000" and "100000 of 100000".
  - A click of a reader selects a row when it can be selected. The bridge took "press" first, which opens it, and a click of a person does not.
  - Entering the list says "List with 9 items", the rows that exist. AccessKit 0.24.0 tells AT-SPI the size of a set only for its items, so Orca counts. Nothing to repair here.
  - `GoToItem` has no action in AccessKit. It is for tests and agents.
- [x] `Window.Announce`. Toasts and errors of a field use it.
- [x] Popups, as a layer and as a window.

Decisions:

- **A popup is in the tree of the window that has opened it**, also with a window of its own. So the focus is always in one tree. What is under the pointer is found only in the window itself.
- **What says something by itself** has `SemanticStates.Live` or `Role.Alert`. An alert interrupts. A lamp does not speak. An announcement is a node that goes with the first update after 5 seconds, because Windows reads its text after the event.
- **An error is said once.** Orca says a new description of what has the keyboard by itself, so there the bridge does not.
- **A hint that quotes a password keeps the last text that was told**, and adds and removes no node. Otherwise each letter would tell whether it is in the hint. An error or a help text of a `PasswordBox` that had the password as a word stays hidden when the password is another one.
- **The number of a slider is rounded** to a thousandth of its range, or to its step. A reader says all digits. A number in a field is not rounded.
- **A number of a reader is a number until the control** (`SemanticRequest.Number`). As a text, 1.234 was 1234 in a German app.
- **A combo box has a field with its value on Linux.** Orca calls it editable then. The other ways are worse: it says a chosen item twice, and a description can be the old one for two seconds.
- **Not there:** the place of each character on the display.

An app without the package has nothing of it: `eng/native/check.sh` looks for its names, and `Counter` has 10,102,216 bytes. The native gallery had 0.8 MB more on macOS, the library itself.

## 4. By a person

A machine can test the tree, not whether it makes sense.

- [x] A list of [ten tasks](../../doc/screen-reader-tasks.md), with the keys for each reader. Orca has said the right words in all of them, played by a script on Linux on Arm.
- [ ] Each task without looking at the screen: Narrator and NVDA on Windows, VoiceOver on macOS, Orca on GNOME. Write what was said into this plan, and fix what a person did not understand.
- [ ] The bridge has never run on Windows. When the gallery ends there with a crash, look for a line with "panicked at" on stderr: AccessKit writes it before it ends the process. Then take `.WithScreenReaders()` out of `samples/Gallery/Program.cs`, or start a sample without it such as `Counter`. If the crash stays, it is not the bridge.
- [ ] High contrast, text at 200 %, a switch device that only has "next" and "press".

Melody gets its own screen reader later. It reads the same updates, as values, over a contract.

## Tests

- [x] On Linux a client of AT-SPI in another process finds, reads and presses a button of a real window, also in CI. On macOS the program asks its own window through the accessibility API, because another process needs a permission that only the user can give.
- [ ] On another computer: a client of UI Automation on Windows.
- [x] Repeat activation and teardown 100 times. Live callbacks, handles and runs return to baseline. Check late actions after close.

## Ends when

The ten tasks work on three systems.

## The reviews

Two models have read the code and tried it, on 2026-12-30. Each finding that was taken has a test in `ReaderEdgeTests`, which fails without the repair. Two have none: the race in the second line, which no test can bring about, and a surface that stayed when a window could not be connected.

- **The process ended**, because a field that was something else for a while did not get its text again.
- A reader on Linux that comes back during an update could end the process too. A password was told after `Clear`. A number was 1000 times too large in a German app. A reader could press a button behind a modal window. A listener that fails kept a reader out.
- Smaller ones: the levels of a tree, the number of items of an emptied list, numbers in a field, the ends of a line, a window that nobody reads.

Not taken:

- **The tree stays in memory when the last reader has gone.** It is freed with the window, and another thread can still ask it.
- **The first error of a password comes later when the first letter is in its text.** It says only that, and to tell the error would tell the same.
- **The number of times that a visual has left a window begins again after a million.** Then an action that is that old could reach it.
- **A change of `Visual.Id` alone is no news.** It is a name for a tool, and set once.
- **A mixed check box is "on" on macOS.** That is in AccessKit.
