---
title: Files and clipboard
---

# Files and clipboard

Ask for a file with the dialog of the system, then read or write it. You get a `FileGrant`: a file that the user has given to your app.

<!-- given:
Window window = null!;
State<string> text = new("");
FileGrant file = null!;
FileList files = null!;
void Open(FileList files) { }
Window CreateWindow() => new("Notes");
-->

```csharp
var open = new Button("Open").Click(async () =>
{
    var filter = new FileDialogFilter("Texts", ["txt", "md"]);
    if (await FileDialog.OpenAsync(window, filter) is { } file)
    {
        await using var stream = await file.OpenReadAsync();
        using var reader = new StreamReader(stream);
        text.Value = await reader.ReadToEndAsync();
    }
});
```

If the user cancels, you get `null`.

| Method | Asks for |
| :--- | :--- |
| `OpenAsync` | One file |
| `OpenSeveralAsync` | Several files |
| `OpenFolderAsync` | A folder |
| `SaveAsync` | A name and a place to save to |

## Save a file

```csharp
var save = new Button("Save as").Click(async () =>
{
    if (await FileDialog.SaveAsync(window, "notes.txt") is { } file)
    {
        var content = text.Value;
        await file.ReplaceAsync(async (stream, cancel) =>
        {
            await using var writer = new StreamWriter(stream, leaveOpen: true);
            await writer.WriteAsync(content.AsMemory(), cancel);
        });
    }
});
```

`SaveAsync` only asks for the place. `ReplaceAsync` writes the file, and the old content stays until the new one is complete. Your function can run on another thread, so read `text.Value` before.

`OpenWriteAsync` empties the file at once. Use it only when nobody needs the old content.

Reading and writing can fail, for example because the disk is full. [When something fails](errors.md) shows how to catch this and tell the user.

`file.Path` is `null` on systems that give your app a file without its path. So work with the `FileGrant`, and use `Path` only when you must.

## Files the user opens with your app

A double-click on a file can start your app, or reach it while it runs:

```csharp
var info = new ApplicationInfo { AppId = "com.example.notes", Name = "Notes" };
Application.Run(Desktop.Default.WithSingleProcess(), info, () =>
{
    var window = CreateWindow();
    void OnOpened(ActivationRequest request) => Open(request.Files);
    Application.Current.Opened += OnOpened;
    window.Closed += (_, _) => Application.Current.Opened -= OnOpened;
    return window;
});
```

`Opened` also gets the files the app was started with, so this is the only place where you open them. Hot reload calls the function again with a new window, so take the handler away with the old one. With `WithSingleProcess`, a second start on Windows or Linux hands its files to the first one and ends.

The system also has to know which files belong to your app. That is part of its installer or its bundle.

## Clipboard

```csharp
var copy = new Button("Copy").Click(async () =>
{
    if (Application.Current.Clipboard is { } clipboard)
    {
        await clipboard.SetTextAsync(text.Value);
    }
});
```

Text fields copy and paste by themselves. You only need this for a button or for other data. `SetAsync` takes a text, files, a picture and formats of your own, all at once:

```csharp
var data = new ClipboardData { Text = "2 files", Files = files };
await Application.Current.Clipboard!.SetAsync(data);
```

`GetTextAsync` and `GetFilesAsync` read it.

## Show, open and delete

```csharp
var app = Application.Current;
await app.Launcher!.OpenAsync(file);            // with the usual app
await app.Launcher!.ShowInFolderAsync(file);    // in the Finder or the Explorer
await app.Trash!.MoveAsync(files);              // to the trash, not deleted
```

`MoveAsync` returns a result for each file, because some may work and others not.

> [!WARNING]
> `OpenAsync` starts a file if it is a program. Only pass it what the user has picked.

## Next step

Your app can now ask for anything. Now show something, starting with [lists and tiles](lists.md).
