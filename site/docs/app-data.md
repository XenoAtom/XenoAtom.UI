---
title: App data and settings
---

# App data and settings

What your app keeps between two starts belongs in a folder of its own. The system says where that is, and your app finds it once it has an id.

<!-- given:
static class MainWindow { public static Window Create(Library library) => new("Books"); }
Library library = null!;
Window window = null!;
-->

```csharp
using XenoAtom.UI;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Sdl;

var info = new ApplicationInfo { AppId = "com.example.books", Name = "Books" };
Application.Run(Desktop.Default, info, static () =>
{
    var folder = Application.Current.Identity!.SettingsFolder!;
    var library = new Library(Path.Combine(folder, "books.json"));
    library.Load();
    return MainWindow.Create(library);
});
```

| System | `SettingsFolder` for this id |
| :--- | :--- |
| Windows | `%APPDATA%\com.example.books` |
| macOS | `~/Library/Application Support/com.example.books` |
| Linux | `~/.config/com.example.books` |

`CacheFolder` is the place for files your app can create again. Both are `null` without an `AppId`, and a folder may not exist before you write to it.

## Load and save

This class holds a list of books and keeps it in a JSON file:

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using XenoAtom.Reactive;
using XenoAtom.UI;

public record Book(string Title, bool IsRead);

[JsonSerializable(typeof(List<Book>))]
partial class BooksJson : JsonSerializerContext;

public sealed partial class Library(string path)
{
    private readonly SemaphoreSlim _oneAtATime = new(1);

    public BindableList<Book> Books { get; } = [];

    [Bindable]
    public partial string Problem { get; set; } = "";

    public void Load()
    {
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            var json = File.ReadAllText(path);
            var books = JsonSerializer.Deserialize(json, BooksJson.Default.ListBook);
            foreach (var book in books ?? [])
            {
                Books.Add(book);
            }
        }
        catch (JsonException)
        {
            File.Move(path, path + ".broken", overwrite: true);
            Problem = "The list was damaged. The old file is still there.";
        }
    }

    public async Task<bool> SaveAsync()
    {
        await _oneAtATime.WaitAsync();
        try
        {
            List<Book> books = [.. Books];
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var type = BooksJson.Default.ListBook;
            await new FileGrant(path).ReplaceAsync((stream, cancel) =>
                JsonSerializer.SerializeAsync(stream, books, type, cancel));
            Problem = "";
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Problem = $"Not saved. {error.Message}";
            return false;
        }
        finally
        {
            _oneAtATime.Release();
        }
    }
}
```

- **`BooksJson`** makes the JSON code when you build. A native program needs this.
- **`ReplaceAsync`** keeps the old file until the new one is complete. It can write on another thread, so it gets a copy of the list.
- **The semaphore** lets one save finish before the next one starts, so an older list never replaces a newer one.
- **A damaged file** is moved aside. Otherwise, the next save would replace it.
- **The path comes from outside**, so a [test](testing.md) can use a temporary folder.

## Save after each change

```csharp
var add = new Command("Add", async () =>
{
    library.Books.Add(new Book("Emma", IsRead: false));
    await library.SaveAsync();
});
```

If saving fails, the change is still in the window. Show the problem there, with a way to [try again](errors.md).

Ask before the window closes with something that could not be saved:

```csharp
var closeAnyway = new DialogButton("Close anyway") { IsDangerous = true };
window.Closing += async e =>
{
    if (!await library.SaveAsync())
    {
        e.IsCanceled = closeAnyway != await Dialog.AskAsync(window,
            "Close without saving?", library.Problem, closeAnyway, DialogButton.Cancel);
    }
};
```

The size and the place of a window need none of this: [`PlacementKey`](windows.md#size-and-place) remembers them.

## Next step

Your app can now ask for anything and remember it. Now show something, starting with [lists and tiles](lists.md).
