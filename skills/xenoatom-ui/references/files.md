# File dialogs, clipboard, system

A file that the user gives to the app is a `FileGrant`. Work with it, not with `Path`, which can be `null` in a sandbox.

```csharp
async Task OpenAsync()
{
    try
    {
        if (await FileDialog.OpenAsync(window, new FileDialogFilter("Texts", ["txt", "md"])) is not { } file)
        {
            return;     // canceled
        }

        await using var stream = await file.OpenReadAsync();
        using var reader = new StreamReader(stream);
        text.Value = await reader.ReadToEndAsync();
    }
    catch (Exception error) when (error is IOException or UnauthorizedAccessException)
    {
        problem.Value = $"Not opened. {error.Message}";
    }
}

async Task SaveAsAsync()
{
    try
    {
        if (await FileDialog.SaveAsync(window, "notes.txt") is { } file)
        {
            var content = text.Value;     // read state before: the function can run on another thread
            await file.ReplaceAsync(async (stream, cancel) =>
            {
                await using var writer = new StreamWriter(stream, leaveOpen: true);
                await writer.WriteAsync(content.AsMemory(), cancel);
            });
        }
    }
    catch (Exception error) when (error is IOException or UnauthorizedAccessException)
    {
        problem.Value = $"Not saved. {error.Message}";
    }
}
```

- `OpenAsync`, `OpenSeveralAsync` (a `FileList`), `OpenFolderAsync`, `SaveAsync`. The first argument is a window or a visual in it. Extensions have no dot. They throw an `IOException` when the system cannot show them, so they stand in the `try` too.
- **Write with `ReplaceAsync`:** the old file stays until the new one is complete, where the app may create a second file beside it. `OpenWriteAsync` empties the file at once.
- From a path: `new FileGrant(path)`. Name: `file.Name`.

## Files that the user opens with the app

```csharp
Application.Run(Desktop.Default.WithSingleProcess(), info, () =>
{
    Application.Current.Opened += request => Open(request.Files);   // also those of the start
    return CreateWindow();
});
```

With `WithSingleProcess` a second start on Windows and Linux hands its files to the first one. The installer, or `Info.plist` on macOS, tells the system which files belong to the app.

## Clipboard, launcher, trash

They are `null` where a system has none.

```csharp
if (Application.Current.Clipboard is { } clipboard)
{
    await clipboard.SetTextAsync(text.Value);
    var pasted = await clipboard.GetTextAsync();                              // null: no text
    await clipboard.SetAsync(new ClipboardData { Text = "2 files", Files = files });
}

await Application.Current.Launcher!.OpenAsync(new Uri("https://example.com"));
await Application.Current.Launcher!.OpenAsync(file);                          // with its usual app
await Application.Current.Launcher!.ShowInFolderAsync(file);
var moved = await Application.Current.Trash!.MoveAsync(files);                // one result for each file
```

`OpenAsync` starts a file that is a program: pass only what the user has picked. Text fields copy and paste by themselves.

More: <https://xenoatom.github.io/ui/docs/files.md>
