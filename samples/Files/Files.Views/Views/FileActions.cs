// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Files.Views;

/// <summary>What the user can do with files: the commands, the menus, and drag and drop with the clipboard.</summary>
internal sealed class FileActions
{
    private readonly Application _application = Application.Current;
    private readonly FilesContext _context;
    private readonly FilesSession _session;
    private readonly Func<PaneView> _getView;
    private readonly Action<Folder, bool> _open;

    // Creates the folder whose name the user writes next.
    private BackgroundTask? _namesNext;

    /// <summary>Initializes a new instance of the <see cref="FileActions"/> class.</summary>
    /// <param name="context">What the views share.</param>
    /// <param name="getView">Gets the pane in which the keys work.</param>
    /// <param name="open">Opens a folder, and says whether in a new tab.</param>
    public FileActions(FilesContext context, Func<PaneView> getView, Action<Folder, bool> open)
    {
        var (session, window) = (context.Session, context.Window);
        (_context, _session, _getView, _open) = (context, session, getView, open);
        Changes = new FileChanges(session.Source, window, task => new FileQuestions(window, session.Zone, task));
        Changes.Ended += OnEnded;
        Undo = new Command("Undo", () => { Changes.Undo(); }) { Icon = Icons.Undo, Gesture = KeyGesture.Primary(Key.Z), CanExecute = () => Changes.UndoName is not null };
        Undo.Bind.Text.BindTo(new Computed<string>(() => Changes.UndoName is { } name ? $"Undo: {name}" : "Undo"));
        NewFolder = new Command("New folder", CreateFolder) { Icon = Icons.FolderPlus, Gesture = KeyGesture.Primary(Key.N, KeyModifiers.Shift), CanExecute = CanAdd, Importance = CommandImportance.High };
        Rename = new Command("Rename", RenameSelected) { Icon = Icons.Edit, Gesture = new KeyGesture(Key.F2), CanExecute = HasSelected };

        // Without another key a Mac would delete a file with the key that goes back in other apps.
        var deletes = _application.KeyboardStyle == KeyboardStyle.Mac ? KeyGesture.Primary(Key.Backspace) : new KeyGesture(Key.Delete);
        Delete = new Command("Move to trash", () => DeleteAll([.. View.GetSelected().Select(static entry => entry.Path)])) { Icon = Icons.Trash, Gesture = deletes, CanExecute = HasSelected };

        // The keys of these three go to the visual with the keyboard, which knows them already. So the commands are only for the menus and the buttons.
        Cut = new Command("Cut", () => { _getView().List.Current.CutToClipboard(); }) { Icon = Icons.Cut, Gesture = KeyGesture.Primary(Key.X), CanExecute = HasSelected };
        Copy = new Command("Copy", () => { _getView().List.Current.CopyToClipboard(); }) { Icon = Icons.Copy, Gesture = KeyGesture.Primary(Key.C), CanExecute = HasSelected };
        Paste = new Command("Paste", () => { _getView().List.Current.PasteFromClipboard(); }) { Icon = Icons.Paste, Gesture = KeyGesture.Primary(Key.V), CanExecute = CanAdd };
        CopyPath = new Command("Copy path", CopyPaths) { Icon = Icons.Link, Gesture = KeyGesture.Primary(Key.C, KeyModifiers.Shift), CanExecute = HasSelected };
        Open = new Command("Open", () => OpenSelected(isApart: false)) { Icon = Icons.External, CanExecute = HasOne };
        OpenApart = new Command("Open in a new tab", () => OpenSelected(isApart: true)) { Icon = Icons.Plus, CanExecute = () => View.GetSelected() is [{ IsFolder: true }] };
        ShowInSystem = new Command("Show in the file manager of the system", ShowInFolder) { Icon = Icons.External, CanExecute = HasOne };
        foreach (var command in (Command[])[Undo, NewFolder, CopyPath])
        {
            window.Commands.Add(command);
        }
    }

    public FileChanges Changes { get; }

    public Command Undo { get; }

    public Command NewFolder { get; }

    public Command Rename { get; }

    public Command Delete { get; }

    public Command Cut { get; }

    public Command Copy { get; }

    public Command Paste { get; }

    public Command CopyPath { get; }

    public Command Open { get; }

    public Command OpenApart { get; }

    public Command ShowInSystem { get; }

    /// <summary>Gets all commands for files, for the list of commands.</summary>
    public IEnumerable<Command> All => [Open, OpenApart, NewFolder, Rename, Cut, Copy, CopyPath, Paste, Delete, Undo, ShowInSystem];

    private FolderView View => _getView().Pane.View;

    private Folder? Current => _getView().Pane.Current;

    /// <summary>Connects the lists of a pane with the commands, the menus and the drags.</summary>
    public void Attach(PaneView view)
    {
        var pane = view.Pane;
        foreach (var list in view.List.All)
        {
            list.Commands.Add(Rename);
            list.Commands.Add(Delete);
            list.ContextMenu(() => CreateMenu(pane));
            list.Drop((DropEvent e, FileSet? set) => Over(e, pane.Current, set), (DropEvent e, FileSet set) => Drop(e, pane.Current, set));
            list.Drop((DropEvent e, FileList? files) => Over(e, pane.Current, files), (DropEvent e, FileList files) => Drop(e, pane.Current, files));
        }

        // The grid itself would write in the cell of one file, although several are selected.
        view.List.Grid.PreviewKeyDown += (Visual _, ref KeyEvent e) =>
        {
            if (e.Key == Key.F2 && e.Modifiers == KeyModifiers.None && !view.List.Grid.IsEditing && pane.View.GetSelected().Count > 1)
            {
                e.IsHandled = true;
                RenameSelected();
            }
        };
        view.List.Grid.DragItems(entries => CreateDrag(pane, entries));
        view.List.Grid.DropOnItems<FileSet>((e, entry, set) => Over(e, GetTarget(e, entry), set), (e, entry, set) => Drop(e, _session.GetFolder(entry), set));
        view.List.Grid.DropOnItems<FileList>((e, entry, list) => Over(e, GetTarget(e, entry), list), (e, entry, list) => Drop(e, _session.GetFolder(entry), list));
        foreach (var tiles in (TileView<FileEntry, long>[])[view.List.Tiles, view.List.Wall])
        {
            tiles.DragItems(entries => CreateDrag(pane, entries));
            tiles.DropOnItems<FileSet>((e, entry, set) => Over(e, GetTarget(e, entry), set), (e, entry, set) => Drop(e, _session.GetFolder(entry), set));
            tiles.DropOnItems<FileList>((e, entry, list) => Over(e, GetTarget(e, entry), list), (e, entry, list) => Drop(e, _session.GetFolder(entry), list));
        }

        var way = view.Head.Way;
        way.DropOnItems<FileSet>((e, folder, set) => Over(e, folder, set), (e, folder, set) => Drop(e, folder, set));
        way.DropOnItems<FileList>((e, folder, list) => Over(e, folder, list), (e, folder, list) => Drop(e, folder, list));
    }

    /// <summary>Connects the tree.</summary>
    public void Attach(TreeView<Folder, long> tree)
    {
        tree.Rename = new TreeRename<Folder>(static folder => folder.Parent is null ? null : folder.Name, (folder, name) => FollowRename(Changes.Rename(folder.Path, name), static () => { })) { Validate = static (_, name) => FileNames.Check(name) };
        tree.DragItems(CreateDrag);
        tree.DropOnItems<FileSet>((e, folder, set) => Over(e, folder, set), (e, folder, set) => Drop(e, folder, set));
        tree.DropOnItems<FileList>((e, folder, list) => Over(e, folder, list), (e, folder, list) => Drop(e, folder, list));
        var rename = new Command("Rename", () => { tree.BeginRename(); }) { Icon = Icons.Edit, Gesture = new KeyGesture(Key.F2), CanExecute = HasFolder };
        var delete = new Command("Move to trash", () =>
        {
            // The arrows with Ctrl go to a folder without opening it.
            if (tree.TryGetCurrent(out var folder) && folder.Parent is not null)
            {
                DeleteAll([folder.Path]);
            }
        }) { Icon = Icons.Trash, Gesture = Delete.Gesture, CanExecute = HasFolder };
        tree.Commands.Add(delete);
        tree.ContextMenu(() => tree.TryGetCurrent(out var folder)
            ? CreateMenu(folder, new MenuItem(new Command("New folder", () => CreateFolder(folder)) { Icon = Icons.FolderPlus }), new MenuItem(rename), new MenuItem(delete) { IsDanger = true })
            : new Menu(new MenuItem(NewFolder)));

        bool HasFolder() => tree.TryGetCurrent(out var folder) && folder.Parent is not null;
    }

    /// <summary>Connects the places of the side bar.</summary>
    public void Attach(ListView<SideBar.SidePlace, long> places)
    {
        places.DropOnItems<FileSet>((e, place, set) => Over(e, place.Folder, set), (e, place, set) => Drop(e, place.Folder, set));
        places.DropOnItems<FileList>((e, place, list) => Over(e, place.Folder, list), (e, place, list) => Drop(e, place.Folder, list));
        places.ContextMenu(() => places.TryGetCurrent(out var place) ? CreateMenu(place.Folder) : null);
    }

    /// <summary>Lets files fall on something that stands for a folder, such as a tab.</summary>
    public void AttachDrop(Visual visual, Func<Folder?> get)
    {
        visual.Drop((DropEvent e, FileSet? set) => Over(e, get(), set), (DropEvent e, FileSet set) => Drop(e, get(), set));
        visual.Drop((DropEvent e, FileList? files) => Over(e, get(), files), (DropEvent e, FileList files) => Drop(e, get(), files));
    }

    /// <summary>The user has written another name for a file in the list.</summary>
    public void RenameFile(FolderView view, FileEntry entry, string name)
    {
        // The new name is there at once. Before the disk has it, nobody can tell the two apart but when it fails.
        view.ShowName(entry.Id, name);
        FollowRename(Changes.Rename(entry.Path, name), () => view.ShowName(entry.Id, entry.Name));
    }

    /// <summary>One file gets its name in the list, and several in a dialog.</summary>
    private async void RenameSelected()
    {
        var view = _getView();
        if (view.Pane.View.GetSelected() is not { Count: > 1 } files)
        {
            view.List.BeginRename();
        }
        else if (await new RenameDialog(_context, files, view.Pane.Current?.Name ?? "").AskAsync() is { } changes)
        {
            Changes.Rename(changes);
        }
    }

    private static async void FollowRename(BackgroundTask task, Action giveBack)
    {
        if (await task.Completion != BackgroundTaskState.Done)
        {
            giveBack();
        }
    }

    private bool HasSelected() => !View.Selection.IsEmpty;

    // Not into a folder that has gone or that nobody can read.
    private bool CanAdd() => Current is not null && View.Error is null;

    private bool HasOne() => View.Selection.Keys.Count == 1;

    /// <summary>Makes the menu for the selected files, or for the open folder when none is selected.</summary>
    private Menu? CreateMenu(FolderPane pane)
    {
        if (pane.View.GetSelected() is not { Count: > 0 } selected)
        {
            return pane.Current is { } open ? CreateMenu(open, new MenuItem(NewFolder), new MenuItem(Paste)) : null;
        }

        var menu = new Menu(new MenuItem(Open));
        if (selected is [{ IsFolder: true } entry] && _session.GetFolder(entry) is { } folder)
        {
            menu.Add(new MenuItem(OpenApart));
            menu.Add(new MenuSeparator());
            AddLooks(menu, folder);
        }

        foreach (var item in (Visual[])[new MenuSeparator(), new MenuItem(Cut), new MenuItem(Copy), new MenuItem(CopyPath), new MenuItem(Paste), new MenuSeparator(), new MenuItem(Rename), new MenuItem(NewFolder), new MenuItem(ShowInSystem), new MenuSeparator(), new MenuItem(Delete) { IsDanger = true }])
        {
            menu.Add(item);
        }

        return menu;
    }

    /// <summary>Makes the menu of a folder in the side bar.</summary>
    private Menu CreateMenu(Folder folder, params ReadOnlySpan<Visual> more)
    {
        var menu = new Menu(new MenuItem(new Command("Open in a new tab", () => _open(folder, true)) { Icon = Icons.Plus }), new MenuSeparator());
        AddLooks(menu, folder);
        if (more.Length > 0)
        {
            menu.Add(new MenuSeparator());
            foreach (var item in more)
            {
                menu.Add(item);
            }
        }

        return menu;
    }

    private void AddLooks(Menu menu, Folder folder)
    {
        if (folder.Place is null)
        {
            var isPinned = _session.Pins.Contains(folder);
            menu.Add(new MenuItem(new Command(isPinned ? "Take the pin away" : "Pin to the side bar", () => _session.SetPinned(folder, !isPinned)) { Icon = Icons.Pin }));
        }

        var colors = new MenuItem("Color", [
            .. Enum.GetValues<FolderColor>().Select(color => new MenuItem(new Command($"{color}", () => _session.SetColor(folder, color)) { CheckedWhen = () => folder.Color == color })),
            new MenuSeparator(),
            new MenuItem(new Command("No color of its own", () => _session.SetColor(folder, null)) { CanExecute = () => folder.OwnColor is not null }),
        ]) { Icon = Icons.Palette };
        menu.Add(colors);
    }

    private void OpenSelected(bool isApart)
    {
        if (View.GetSelected() is [var entry])
        {
            _getView().Open(entry, isApart);
        }
    }

    private async void CopyPaths()
    {
        var paths = View.GetSelected().Select(static entry => entry.Path).ToArray();
        if (paths.Length > 0 && _application.Clipboard is { } clipboard)
        {
            try
            {
                await clipboard.SetTextAsync(string.Join('\n', paths));
            }
            catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException)
            {
                _context.Say("The clipboard does not take it. Another app can hold it for a moment.");
                return;
            }

            _context.Say(paths.Length == 1 ? "The path is on the clipboard" : $"{paths.Length} paths are on the clipboard");
        }
    }

    private void CreateFolder()
    {
        if (Current is { } folder)
        {
            CreateFolder(folder);
        }
    }

    private void CreateFolder(Folder folder) => _namesNext = Changes.CreateFolder(folder.Path);

    private void DeleteAll(IReadOnlyList<string> paths)
    {
        if (paths.Count > 0)
        {
            Changes.Delete(paths);
        }
    }

    private async void ShowInFolder()
    {
        if (View.GetSelected() is not [var entry])
        {
            return;
        }

        if (_session.Source.GetLocalPath(entry.Path) is not { } path || _application.Launcher is not { } launcher)
        {
            _context.Say("This disk is only played, so no other app can show its files.");
        }
        else if (!await launcher.ShowInFolderAsync(new FileGrant(path)))
        {
            _context.Say($"No app shows {VisibleText.Of(entry.Name)}.");
        }
    }

    /// <summary>A work has ended, so the folders are read again, and what is new is selected.</summary>
    private void OnEnded(WorkRun run, BackgroundTask task)
    {
        if (_session.HasEnded)
        {
            return;
        }

        _session.RefreshAll();
        _session.ReadSpaces();
        var view = _getView();
        var names = run.Placed.Where(path => Path.GetDirectoryName(path) == view.Pane.OpenFolder?.Path).Select(static path => Path.GetFileName(path)!).ToArray();
        if (task == _namesNext && names is [var name])
        {
            view.List.RenameWhenThere(name);
        }
        else if (names.Length > 0)
        {
            view.Pane.View.SelectWhenThere(names);
        }

        var trashed = run.Steps.Count(static step => step is UndoStep.Trashed);
        if (run.Notes.Count > 0)
        {
            _context.Say(string.Join('\n', run.Notes.Take(3)));
        }
        else if (trashed > 0 && run.Placed.Count == 0)
        {
            _context.Say($"{FileTexts.GetCount(trashed, "item is", "items are")} in the trash", Undo);
        }
    }

    private DragData? CreateDrag(FolderPane pane, IReadOnlyList<FileEntry> entries) => CreateDrag([.. entries.Select(static entry => entry.Path)], pane.OpenFolder);

    private DragData? CreateDrag(IReadOnlyList<Folder> folders)
        => folders.Any(static folder => folder.Parent is null) ? null : CreateDrag([.. folders.Select(static folder => folder.Path)], folders is [var folder] ? folder.Parent : null);

    private DragData CreateDrag(IReadOnlyList<string> paths, Folder? folder)
    {
        var isTogether = folder is not null && paths.All(path => Path.GetDirectoryName(path) == folder.Path);
        var set = new FileSet(paths, isTogether ? folder!.Path : null, folder?.Stamp?.Number.Disk);
        var names = string.Join('\n', paths.Select(Path.GetFileName));

        // Other apps need a path of this computer. A disk that is only played has none, and gives them the names.
        var files = paths.Select(_session.Source.GetLocalPath).OfType<string>().ToArray();
        return new DragData(set, files.Length == paths.Count ? [new FileList(files), names] : [names]) { Ended = _ => _session.RefreshAll() };
    }

    /// <summary>Gets the folder of a row, for something that is above it. A paste is always for the open folder.</summary>
    private Folder? GetTarget(DropEvent e, FileEntry entry) => e.IsPaste ? null : _session.GetFolder(entry);

    private static void Over(DropEvent e, Folder? target, FileSet? set)
    {
        if (target is null || set is null || e.Effect == DropEffect.Link)
        {
            e.Effect = DropEffect.None;
            return;
        }

        if (!e.IsPaste && e.Modifiers == KeyModifiers.None)
        {
            // As in each file manager: on one disk it moves, which takes no time. To another one, or where nobody knows, it is a copy.
            e.Effect = set.Disk is { } disk && !target.IsLink && target.Stamp?.Number.Disk == disk ? DropEffect.Move : DropEffect.Copy;
        }

        // The work itself asks the disk. This is only for the sign at the pointer.
        var path = target.Path;
        if (set.Paths.Any(dragged => path.StartsWith(dragged + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
        {
            e.Refuse("A folder cannot go into itself");
        }
        else if ((e.Effect == DropEffect.Move && set.Folder == path) || set.Paths.Contains(path))
        {
            e.Effect = DropEffect.None;
        }
    }

    private static void Over(DropEvent e, Folder? target, FileList? files)
    {
        // What this app drags is a set of its own, and was asked for before.
        if (target is null || !e.IsFromOutside || e.Effect == DropEffect.Link)
        {
            e.Effect = DropEffect.None;
        }
    }

    private void Drop(DropEvent e, Folder? target, FileSet set)
    {
        if (target is not null)
        {
            Changes.Transfer(set.Paths, target.Path, e.Effect == DropEffect.Move);
        }
    }

    private void Drop(DropEvent e, Folder? target, FileList files)
    {
        var paths = files.Select(file => file.Path is { } path ? _session.Source.GetPath(path) : null).OfType<string>().ToArray();
        if (target is null || paths.Length < files.Count)
        {
            // All or nothing: the user would not see which ones are missing.
            e.Effect = DropEffect.None;
            _context.Say(_session.Source.GetPath(Path.GetTempPath()) is null ? "This disk is only played, so no file of the computer can come here." : "Some of these files have no place on this computer.");
            return;
        }

        Changes.Transfer(paths, target.Path, e.Effect == DropEffect.Move);
    }
}
