# System

An app that shows what a computer does: its processes or services, the processor, the memory, the disks and a log. It adds no control to XenoAtom.UI.

```sh
dotnet run --project samples/System/SystemApp.Desktop
dotnet run --project samples/System/SystemApp.Desktop -- --practice
```

The first one shows the processes of this computer. `--practice` plays a machine with 48 services, and nothing that you do there reaches the computer. `--renderer software` draws with the CPU. The terminal is free again when the window is open. `--wait` keeps it, and shows what the app writes.

| Project | What it has |
| :--- | :--- |
| `SystemApp.Views` | The model, the sources and the views. It knows no window system, so each app can take it |
| `SystemApp.Desktop` | The program for Windows, macOS and Linux |
| `../../src/SystemApp.Tests` | The tests, with a picture of each page. They use the played machine |

## How it works

- **`ISystemSource`** gives a snapshot when somebody asks, and does what the user has chosen. `ComputerSource` reads this computer, and `PracticeSource` plays one. Another one can ask a machine in the network.
- **`SystemSession`** asks again and again, and keeps one `Entry` for each process or service. A snapshot changes only the values of an entry, so its row, its curve and its window stay the same.
- **Hidden, it rests:** when nobody can see a window of the app, nothing is measured and no timer runs.
- **Without an answer** the last values stay. They are fainter, each window says since when, and nothing can be done, also with a question that was open before.
- **A row does not go away below the pointer:** the grid is sorted again with new values, but not while the pointer is over it.

## Ending a process

- The app asks first, and Enter chooses the safe answer.
- A system gives the number of a process that has ended to another one. So a process is its number and its start. The app remembers both before it asks, and `ComputerSource` compares both before it ends something. Otherwise nothing happens, and the app says so.
- "End" asks the process, which can save its work: with `SIGTERM`, or on Windows by closing its window. "End at once" does not ask it.
- The app does not end itself, nor the first process of the system.

## What it does not show

- The load of a process that this user may not read, such as most of those of the system. It has a dash there, and cannot be ended.
- The services of an operating system. There is one source for each kind of system to write for this.
