# Editor

A small IDE for a folder. Texts and tools are panes that you drag where you want them, also into windows of their own: the files, find and replace in all files, an outline, the changes against git, the problems, and the output of `dotnet`. It goes to a file by a part of its name, completes words, and has unsaved texts again after a crash. It adds no control to XenoAtom.UI.

```sh
dotnet run --project samples/Editor/Editor.Desktop -- .
dotnet run --project samples/Editor/Editor.Desktop -- --practice
```

The first one opens the folder that is given, here this repository. Without one it opens the folders of the last time. `--practice` plays a small project in memory, so nothing that you do there reaches your files. Its `data/stations.json` lacks a comma, which the editor finds. `--renderer software` draws with the CPU. The terminal is free again when the window is open. `--wait` keeps it, and shows what the app writes.

| Project | What it has |
| :--- | :--- |
| `Editor.Views` | The model, the disk and the views. It knows no window system, so each app can take it |
| `Editor.Desktop` | The program for Windows, macOS and Linux |
| `../../src/Editor.Tests` | The tests, with pictures. They use the played disk, or a folder that they have made themselves under the temporary folder |

## The keys

On a Mac it is <kbd>Cmd</kbd> in the place of <kbd>Ctrl</kbd>.

| Keys | What they do |
| :--- | :--- |
| <kbd>Ctrl</kbd>+<kbd>P</kbd> | Go to a file. `win:120` goes to a line of it |
| <kbd>Ctrl</kbd>+<kbd>K</kbd> or <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>P</kbd> | Run a command. All commands are there, with their keys |
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>F</kbd>, <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>H</kbd> | Find in all files, and replace |
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>B</kbd>, <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>T</kbd> | Build, and test. Both save all files first |
| <kbd>Ctrl</kbd>+<kbd>\\</kbd> | Open the text a second time, beside the first one |
| <kbd>Ctrl</kbd>+<kbd>B</kbd>, <kbd>Ctrl</kbd>+<kbd>J</kbd>, <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>M</kbd> | The files, the output and the problems. Again, and they fold |
| <kbd>F8</kbd>, <kbd>Shift</kbd>+<kbd>F8</kbd> | To the next problem, and to the one before |
| <kbd>Ctrl</kbd>+<kbd>Tab</kbd> | The panes, the last one first |
| <kbd>Alt</kbd>+<kbd>Left</kbd>, <kbd>Alt</kbd>+<kbd>Right</kbd> | Back to where you were, and forward |

## How it works

- **`DockView`** has all panes, and `EditorWindow` says what each one is. There are two layouts, one for writing and one for a build. The window goes to the second one when a build starts, and back when all was right. An option turns this off.
- **`OpenDocument`** is a tab by its number, so a file keeps its tab when it gets another name. The file is read when somebody sees it for the first time.
- **`DotNetRun`** builds and tests with the real `dotnet`, and `DotNetReader` finds the problems in what it writes. **`GitChanges`** asks the real `git`.
- **Syntax highlighting** uses the small C#, JSON and XML scanners in the Gallery. For other languages, such as Python, Rust, JavaScript and Markdown, `FileKind` selects a [Tint](https://github.com/sebastienros/tint) grammar by name. Both the file and its changes use the same set. A file without a grammar stays plain.
- **`DifferenceEditor`** shows what was changed in a file, with the line numbers of both texts and the colors of the language. It is a `DocumentEditor` with a margin of its own.
- **To open a folder starts no program,** because what is in a folder can say what a program does there. Git runs once you look at the changes, and `dotnet` when you build.
- **`IDisk`** is all that the app knows of a disk. `ComputerDisk` is this computer, and `PracticeDisk` plays one in memory.
- **`OpenText`** is one text, also when it is open twice. Its `TextDocument` has the steps of undo, and its `Outside` says that another program has changed the file. A file with changes of the user is written only when the user has chosen.
- **A save** writes a new file beside the old one and puts it in its place. So the old one is whole when the disk is full or the process ends.
- **`UnsavedKeeper`** writes a text that is not saved into the folder of the app, at most two seconds after the last key. Only the user can read it. A test kills the process at random moments and looks at what comes back.
- **`FileIndex`** has the names of all files without what `.gitignore` leaves out. **`FolderSearch`** reads the files on some threads and gives the matches as it finds them, so it never uses an old list.
- **`FolderReplacement`** searches each file again before it writes it, and takes all of it back as one step.
- **Names from the disk** are shown with `VisibleText`, so a name cannot hide its ending or put a sentence into a question. The app works with the real name.
- **`FileKind`** says the color, the sign, the colorizer and the pairs of a kind of file. Add one there for another language.
- **`JsonChecker`** goes on after an error, so it finds several.

There is no language server, no Markdown and no file of 100 MB that is colored. The plan with the reasons is [here](../../.alta/plans/2026-12-29-ui-16-editor.md#4-the-app).
