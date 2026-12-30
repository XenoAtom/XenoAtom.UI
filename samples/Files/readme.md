# Files

An app that shows the files of a disk. It adds no control to XenoAtom.UI.

```sh
dotnet run --project samples/Files/Files.Desktop
dotnet run --project samples/Files/Files.Desktop -- --practice
```

The first one shows the files of this computer, and begins in the folder of the user or in the one that is given. `--practice` plays a disk in memory, so nothing that you do there reaches your files. `--software` draws with the CPU.

| Project | What it has |
| :--- | :--- |
| `Files.Views` | The model, the sources and the views. It knows no window system, so each app can take it |
| `Files.Desktop` | The program for Windows, macOS and Linux |
| `../../src/Files.Tests` | The tests, with pictures. They use the played disk, or a folder that they have made themselves under the temporary folder |

## How it works

- **`IFileSource`** is all that the app knows of a disk. `ComputerFiles` is this computer, and `PracticeFiles` plays a disk that can be slow, not readable or away.
- **No thread of the app waits for the disk.** Each call has a thread of its own, because a disk of the network can hang for minutes and would otherwise take the threads of all others.
- **`FolderReader`** knows what is in one folder. A notification of the system is only a hint for it: it reads the whole folder again and compares. So a notification that is lost, late or doubled does no harm. Each second it also compares the date of the folder, but only while somebody can see the window.
- **`ArrangedEntries`** sorts and filters on that thread too, and tells the list what has to change. At most 64 changes are written one by one, so that rows and the selection keep their place.
- **`Folder`** is one object as long as the folder exists. It is found by the number that the system gives it, so it stays open and selected when it gets another name.
- **The preview** opens no pipe and no device, because reading them can wait forever, and no file that is only in a cloud, because reading it would load it.
