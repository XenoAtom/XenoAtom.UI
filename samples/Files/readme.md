# Files

A file manager: a tab for each open folder, tiles, a wall of pictures or a list, two folders side by side, filters, a preview, and copy, move, trash and other names with Undo. It adds no control to XenoAtom.UI.

```sh
dotnet run --project samples/Files/Files.Desktop
dotnet run --project samples/Files/Files.Desktop -- --practice
```

The first one shows the files of this computer, and begins in the folder of the user or in the one that is given. `--practice` plays a disk in memory, so nothing that you do there reaches your files. `--renderer software` draws with the CPU. The terminal is free again when the window is open. `--wait` keeps it, and shows what the app writes.

Open Pictures on the practice disk to see the [photos shared with Gallery](../Pictures/readme.md). Switch from tiles to the wall to see each picture in its original shape.

| Project | What it has |
| :--- | :--- |
| `Files.Views` | The model, the sources and the views. It knows no window system, so each app can take it |
| `Files.Desktop` | The program for Windows, macOS and Linux |
| `../../src/Files.Tests` | The tests, with pictures. They use the played disk, or a folder that they have made themselves under the temporary folder |

## How it works

- **`IFileSource`** is all that the app knows of a disk. `ComputerFiles` is this computer, and `PracticeFiles` plays a disk that can be slow, not readable or away.
- **No thread of the app waits for the disk.** Each call has a thread of its own, because a disk of the network can hang for minutes and would otherwise take the threads of all others.
- **`FolderReader`** knows what is in one folder. A notification of the system is only a hint for it: it reads the whole folder again and compares. So a notification that is lost, late or doubled does no harm. While somebody can see the window, it also looks at the date of the folder each second, and reads the folder that is shown again at a cheap rest, because a file that grows does not change that date.
- **`ArrangedEntries`** sorts and filters on that thread too, and tells the list what has to change. At most 64 changes are written one by one, so that rows and the selection keep their place.
- **`Folder`** is one object as long as the folder exists. It is found by the number that the system gives it and the time when it was made, so it stays open and selected when it gets another name.
- **`FileTransfer`** copies to a hidden name beside the target, and gives the real name in a step that never replaces something. To another disk it compares both contents before it deletes the source. `UndoEntry` takes a work back only when all its files are still as it has left them.
- **`FileContents`** makes the small pictures on two threads, only for what is shown, and keeps up to 192 MB of them.
- **`FilesMemory`** keeps the tabs, the pinned folders and the view of each folder for the next start. The practice disk keeps nothing.
- **The preview** opens no pipe and no device, because reading them can wait forever, and no file that is only in a cloud, because reading it would load it.
