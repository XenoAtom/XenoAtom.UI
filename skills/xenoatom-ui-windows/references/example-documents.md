# An editor for several files

Docking, open and save, a dot for unsaved work, and questions before closing.

```csharp
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace Notes;

public sealed class Workspace
{
    private readonly Dictionary<string, TextDocument> _documents = [];
    private readonly LogDocument _log = new();
    private readonly DockView _dock;
    private readonly Window _window;

    public Workspace()
    {
        _dock = new DockView(CreatePane)
        {
            Layout = new DockLayout(new DockGroup()).WithTools(DockSide.Bottom, new DockGroup("log"), 160),
            EmptyContent = new TextBlock("Open a file to begin").Color(ThemeColor.InkSoft)
                .HorizontalAlignment(HorizontalAlignment.Center).VerticalAlignment(VerticalAlignment.Center),
        };
        var open = new Command("Open", OpenAsync) { Icon = Icons.FolderOpen, Gesture = KeyGesture.Primary(Key.O) };
        var save = new Command("Save", async () => { await SaveAsync(_dock.ActiveDocument!); })
        {
            Icon = Icons.Save,
            Gesture = KeyGesture.Primary(Key.S),
            CanExecute = () => _dock.ActiveDocument is { IsChanged: true },
        };
        _window = new Window("Notes")
        {
            Width = 960,
            Height = 640,
            PlacementKey = "main",
            TitleBar = new TitleBar
            {
                Content = new MenuBar(new MenuBarItem("File", new MenuItem(open), new MenuItem(save))),
            },
            Content = new EdgeLayout().Top(new ToolBar(open, save)).Center(_dock),
        };
        _window.Commands(open, save);
        _dock.Closing += async e => e.IsCanceled = !await AskToSaveAsync(e.Panes);
        _window.Closing += async e => e.IsCanceled = !await AskToSaveAsync(_dock.Panes);
    }

    public static Window Create() => new Workspace()._window;

    private DockPane? CreatePane(DockKey key)
    {
        if (key.Name == "log")
        {
            return new DockPane("Log", () => new LogView(_log) { Name = "Log" }) { Icon = Icons.Log };
        }

        if (!_documents.TryGetValue(key.Name, out var document))
        {
            return null;
        }

        return new DockPane(Path.GetFileName(key.Name), () => new CodeEditor(document) { Name = key.Name, WrapsLines = true })
        {
            IsDocument = true,
            Icon = Icons.File,
        }.IsChanged(() => document.IsModified);
    }

    private async Task OpenAsync()
    {
        foreach (var file in await FileDialog.OpenSeveralAsync(_window, new FileDialogFilter("Texts", ["txt", "md"])))
        {
            var key = file.Path ?? file.Name;
            _documents.TryAdd(key, TextDocument.Open(file));
            _dock.Show(key, DockPlace.Documents);
            _log.Add($"Opened {file.Name}");
        }
    }

    // false: nothing was written, and the log says why
    private async Task<bool> SaveAsync(DockPane pane)
    {
        var document = _documents[pane.Key.Name];
        try
        {
            if (await document.SaveAsync(document.File!))
            {
                _log.Add($"Saved {pane.Title}");
                return true;
            }

            _log.Add(LogSeverity.Error, $"{pane.Title} has changed on the disk. Nothing was written.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _log.Add(LogSeverity.Error, $"{pane.Title} was not saved. {error.Message}");
        }

        _dock.Show("log");
        return false;
    }

    // false: the user wants to stay, or saving has failed
    private async Task<bool> AskToSaveAsync(IEnumerable<DockPane> panes)
    {
        DockPane[] changed = [.. panes.Where(static pane => pane is { IsDocument: true, IsChanged: true })];
        if (changed.Length == 0)
        {
            return true;
        }

        var answer = await Dialog.AskAsync(_window, $"Save {string.Join(", ", changed.Select(static pane => pane.Title))}?",
            DialogButton.Save, DialogButton.Discard, DialogButton.Cancel);
        if (answer != DialogButton.Save)
        {
            return answer == DialogButton.Discard;
        }

        foreach (var pane in changed)
        {
            if (!await SaveAsync(pane))
            {
                return false;
            }
        }

        return true;
    }
}
```

Start it with `Application.Run(Desktop.Default, info, Notes.Workspace.Create)`. The layout for the next start: [docking-layouts](docking-layouts.md).
