# Files

<!-- given:
FileGrant file = null!, fonts = null!;
FileList files = null!;
CancellationToken token = default;
Window window = null!;
TestApplication app = null!;
void Open(FileGrant file) { }
void Open(FileList files) { }
void Save(FileGrant file) { }
sealed class NotesView : Component { public void Open(FileList files) { } protected override Visual Build() => new TextBlock(); }
List<string> failed = [];
-->

How an app gets files from its user, and what it does with them. All of it uses `FileGrant`: a file or a folder that the user has given to the app.

## A file is a grant

```csharp
var name = file.Name;                                 // "letter.txt"
await using var stream = await file.OpenReadAsync();  // or OpenWriteAsync, which begins with an empty file
var path = file.Path;                                 // null where the system gives only access
```

`ReplaceAsync` gives a file a new content without a moment in which it has only a part of it, and `GetStampAsync` tells whether somebody else has changed it. [Large texts](documents.md) use both.

Read `Path` only when nothing else helps. Some systems give an app access to a file and no path. `FileList` has several files.

## Ask for a file

<!-- in: abstract class PictureView : Component -->
```csharp
if (await FileDialog.OpenAsync(this, new FileDialogFilter("Pictures", ["png", "jpg"])) is { } picture)
{
    Open(picture);
}

if (await FileDialog.SaveAsync(this, "letter.txt") is { } letter)
{
    Save(letter);
}

var several = await FileDialog.OpenSeveralAsync(this);
var folder = await FileDialog.OpenFolderAsync(this);
```

The first argument is the window, or a visual in it. For a title, a first folder or a `CancellationToken`, create the dialog:

<!-- in: abstract class FontsView : Component -->
```csharp
await new FileDialog(FileDialogKind.Open) { Title = "Choose a font", StartFolder = fonts }.ShowAsync(this, token);
```

- **A user who cancels gives no file:** `null`, or an empty list. This is no error.
- **A system that cannot show the dialog** gives an `IOException` with the reason. On Linux this happens without a portal of the desktop and without the program `zenity`. `Application.HasFileDialogs` is `false` for a window system that has no dialogs at all.
- **A window has one dialog at a time.** A second one gives no file at once, so two clicks on a button do not open two.
- **When the window closes,** the answer is no file.
- `SaveAsync` writes nothing. The system asks the user whether to replace a file that is there.

| | What shows the dialog |
| :--- | :--- |
| macOS | A sheet of the system |
| Windows | The dialogs of the shell. Nobody has tried them yet |
| Linux | The portal of the desktop, or `zenity` |

In a test nothing appears, and the test is the user:

```csharp
app.Find(Role.Button, "Open").Click();
var filters = app.System.Dialogs.Open.Single().Filters; // what the app has asked for
app.System.Dialogs.Answer("/pictures/sea.png");         // or Cancel(), or Fail("There is no portal.")
```

An agent sees that a dialog is open in the `help` of the window.

## Files that the user drops

```csharp
window.Drop((DropEvent e, FileList files) => Open(files));
```

A [`DropZone`](drag-and-drop.md#a-place-for-files) says what somebody can drop, and has a button for the dialog too. See [Drag and drop](drag-and-drop.md).

## Files that the user opens with the app

```csharp
Application.Run(Desktop.Default.WithSingleProcess(), new ApplicationInfo { AppId = "com.example.notes" }, () =>
{
    var notes = new NotesView();
    Application.Current.Opened += request => notes.Open(request.Files);
    return new Window("Notes") { Content = notes };
});
```

`Opened` is called when the user opens files with the app, or starts it again. The window that was active last comes to the front before. `request.Files` is empty for a start without files, and `request.Arguments` has all texts of the command line, such as a link that belongs to the app.

- **What starts the app** comes here too, as soon as something listens. So this is the only place that opens files.
- **macOS** tells a bundle which files to open, with or without `WithSingleProcess`. The bundle names its kinds of files in `CFBundleDocumentTypes`.
- **Windows and Linux** start another process for each file. With `WithSingleProcess()` this one gives its files to the first one and ends, and without it, it is an app of its own. The app needs an `AppId`.
- Each user has a process of their own, and on Windows each session.
- When the first process has no time for the files within three seconds, the second one runs too and opens them, and the first one does not.
- With Wayland, the desktop decides whether the window may come to the front. It can also only mark it.

In a test, `app.System.Open("/tmp/a.txt")` opens a file with the app.

## Copy and paste files

```csharp
var clipboard = Application.Current.Clipboard!;
await clipboard.SetAsync(new ClipboardData { Files = files, IsCut = true });

var (pasted, isCut) = await clipboard.GetFilesAsync();      // also from the Finder, the Explorer or the program of a desktop
```

`IsCut` is a wish of the user: nothing happens to the files until somebody pastes, and then the app that pastes moves them. Delete a source only after its copy is complete. macOS has no such sign, so files come from there as a copy. See [Clipboard](text.md#clipboard) for the other formats.

## Open a file with another app

```csharp
await Application.Current.Launcher!.OpenAsync(file);              // the app that the user has chosen for it
await Application.Current.Launcher!.ShowInFolderAsync(file);      // the Finder, the Explorer, or the program of the desktop
```

Both tell whether something was found for it. Opening a program starts it, so give it only what the user has picked. `file.GetLink()` is the link `file:` for other programs.

## The trash

```csharp
foreach (var (file, error) in await Application.Current.Trash!.MoveAsync(files))
{
    if (error is not null) { failed.Add($"{file.Name}: {error.Message}"); }
}
```

- **Each file has its own result,** and one that fails stays where it was and does not stop the others.
- **Nothing is deleted** because the trash cannot take it, with one exception that the user decides: Windows asks before it destroys what the recycle bin cannot take, such as a file of the network.
- **`CancellationToken`** ends the work between two files.
- **It comes back** with `RestoreAsync(result)`, for an undo. This never replaces what has the name now. It needs `Place` of the result, where the file is in the trash. Windows does not tell it, so there the user takes the file out of the recycle bin.
- Nothing here empties a trash.

| | Where it goes |
| :--- | :--- |
| macOS | The trash of the disk with the file |
| Windows | The recycle bin |
| Linux | The trash of [freedesktop.org](https://specifications.freedesktop.org/trash-spec/latest/): in the home folder, or on the disk of the file. A disk on which the user cannot make one keeps the file |

In a test nothing moves: `app.System.Trash.Files` has what the app has put there, `Restored` what it has brought back, and `Answer` gives an error for a file. `app.System.Launcher` has `Files` and `ShownFiles`.

## Icons for files

`FileIcons.Get(name)` finds an icon by the ending of the name: text, code, picture, sound, film, archive, table, font, program, disk, and `Icons.File` for the rest. Take `Icons.Folder` for a folder.
