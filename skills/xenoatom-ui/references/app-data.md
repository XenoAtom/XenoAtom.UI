# Settings and data for the next start

| To keep | Use |
| :--- | :--- |
| Size and place of a window | `PlacementKey = "main"` on the window, and an `AppId` |
| Settings, documents of the app | A file in `Application.Current.Identity!.SettingsFolder` |
| What can be made again | `Identity.CacheFolder` |
| A password or token | The store of the system. The library has none |

Both folders are `null` without an `AppId` in `ApplicationInfo`, and may not exist before you write. A `DockView` has `SaveLayouts()` for its layout as text. For the columns of a grid save `Width`, their order and `Sorts` yourself.

## A model that loads and saves

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using XenoAtom.Reactive;
using XenoAtom.UI;

public record Book(string Title, bool IsRead);

[JsonSerializable(typeof(List<Book>))]
partial class LibraryJson : JsonSerializerContext;      // NativeAOT needs the generated code

public sealed partial class Library(string path)      // the path from outside: a test gives a temporary one
{
    private readonly SemaphoreSlim _oneAtATime = new(1);
    private bool _isUnread;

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
            try
            {
                Books.AddRange(JsonSerializer.Deserialize(File.ReadAllText(path), LibraryJson.Default.ListBook) ?? []);
            }
            catch (JsonException)
            {
                File.Move(path, path + ".broken", overwrite: true);      // or the next save would replace it
                Problem = "The list was damaged. The old file is still there.";
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _isUnread = true;                         // a save would replace what nobody has seen
            Problem = $"Not read. {error.Message}";
        }
    }

    public async Task<bool> SaveAsync()
    {
        if (_isUnread)
        {
            return false;
        }

        await _oneAtATime.WaitAsync();                // an older list never replaces a newer one
        try
        {
            List<Book> books = [.. Books];            // a copy: the function runs on another thread
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await new FileGrant(path).ReplaceAsync((stream, cancel) =>
                JsonSerializer.SerializeAsync(stream, books, LibraryJson.Default.ListBook, cancel));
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

Create it in the function that builds the window:

```csharp
Application.Run(Desktop.Default, info, static () =>
{
    var library = new Library(Path.Combine(Application.Current.Identity!.SettingsFolder!, "books.json"));
    library.Load();
    return MainWindow.Create(library);
});
```

- `Load` runs before the first picture. That is right for a small file: no list appears empty first. Load a large one with `AsyncState<T>`, and do not save before it is there.
- Save after each change, in the command that makes it. When saving fails, show `Problem` with a way to try again, and ask in `Closing`: skill `xenoatom-ui-windows`.
- To save on any change of a value: `view.Watch(() => settings.Theme, _ => Save())`. It is called once at the start too.
- Use the source generator of `System.Text.Json`. Reflection does not work with NativeAOT.

More: <https://xenoatom.github.io/ui/docs/app-data.md>
