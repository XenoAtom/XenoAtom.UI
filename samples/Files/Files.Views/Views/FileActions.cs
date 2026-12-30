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
    private readonly FilesSession _session;
    private readonly Window _window;
    private readonly Command _undo;
    private readonly Command _newFolder;
    private readonly Command _rename;
    private readonly Command _delete;
    private readonly Command _cut;
    private readonly Command _copy;
    private readonly Command _paste;
    private readonly Command _show;
    private FileGrid _files = null!;

    // Creates the folder whose name the user writes next.
    private BackgroundTask? _namesNext;

    public FileActions(FilesSession session, Window window, TimeZoneInfo zone)
    {
        (_session, _window) = (session, window);
        Changes = new FileChanges(session.Source, window, task => new FileQuestions(window, zone, task));
        Changes.Ended += OnEnded;
        _undo = new Command("Undo", () => { Changes.Undo(); }) { Icon = Icons.Undo, Gesture = KeyGesture.Primary(Key.Z), CanExecute = () => Changes.UndoName is not null };
        _undo.Bind.Text.BindTo(new Computed<string>(() => Changes.UndoName is { } name ? $"Undo: {name}" : "Undo"));
        _newFolder = new Command("New folder", CreateFolder) { Icon = Icons.FolderPlus, Gesture = KeyGesture.Primary(Key.N, KeyModifiers.Shift), CanExecute = () => session.Current is not null };
        _rename = new Command("Rename", () => _files.BeginRename()) { Icon = Icons.Edit, Gesture = new KeyGesture(Key.F2), CanExecute = () => session.View.Selection.Keys.Count == 1 };

        // Without another key a Mac would delete a file with the key that goes back in other apps.
        var deletes = _application.KeyboardStyle == KeyboardStyle.Mac ? KeyGesture.Primary(Key.Backspace) : new KeyGesture(Key.Delete);
        _delete = new Command("Delete", () => Delete([.. session.View.GetSelected().Select(static entry => entry.Path)])) { Icon = Icons.Trash, Gesture = deletes, CanExecute = HasSelected };

        // The keys of these three go to the visual with the keyboard, which knows them already. So the commands are only for the menus.
        _cut = new Command("Cut", () => { _files.Grid.CutToClipboard(); }) { Icon = Icons.Cut, Gesture = KeyGesture.Primary(Key.X), CanExecute = HasSelected };
        _copy = new Command("Copy", () => { _files.Grid.CopyToClipboard(); }) { Icon = Icons.Copy, Gesture = KeyGesture.Primary(Key.C), CanExecute = HasSelected };
        _paste = new Command("Paste", () => { _files.Grid.PasteFromClipboard(); }) { Icon = Icons.Paste, Gesture = KeyGesture.Primary(Key.V), CanExecute = () => session.Current is not null };
        _show = new Command("Show in the file manager of the system", ShowInFolder) { Icon = Icons.External, CanExecute = () => session.View.Selection.Keys.Count == 1 };
    }

    public FileChanges Changes { get; }

    /// <summary>Connects what shows files with the commands, the menus and the drags.</summary>
    public void Attach(FileGrid files, TreeView<Folder, long> tree, Breadcrumb<Folder> way)
    {
        _files = files;
        _window.Commands.Add(_undo);
        _window.Commands.Add(_newFolder);
        files.Grid.Commands.Add(_delete);
        files.Grid.ContextMenu(CreateMenu);
        files.Grid.DragItems(CreateDrag);
        files.Grid.DropOnItems<FileSet>((e, entry, set) => Over(e, GetTarget(e, entry), set), (e, entry, set) => Drop(e, _session.GetFolder(entry), set));
        files.Grid.DropOnItems<FileList>((e, entry, list) => Over(e, GetTarget(e, entry), list), (e, entry, list) => Drop(e, _session.GetFolder(entry), list));
        files.Grid.Drop((DropEvent e, FileSet? set) => Over(e, _session.Current, set), (DropEvent e, FileSet set) => Drop(e, _session.Current, set));
        files.Grid.Drop((DropEvent e, FileList? list) => Over(e, _session.Current, list), (DropEvent e, FileList list) => Drop(e, _session.Current, list));

        tree.Rename = new TreeRename<Folder>(static folder => folder.Parent is null ? null : folder.Name, (folder, name) => Rename(folder, name)) { Check = static (_, name) => FileNames.Check(name) };
        tree.DragItems(CreateDrag);
        tree.DropOnItems<FileSet>((e, folder, set) => Over(e, folder, set), (e, folder, set) => Drop(e, folder, set));
        tree.DropOnItems<FileList>((e, folder, list) => Over(e, folder, list), (e, folder, list) => Drop(e, folder, list));
        var renameFolder = new Command("Rename", () => { tree.BeginRename(); }) { Icon = Icons.Edit, Gesture = new KeyGesture(Key.F2), CanExecute = HasFolder };
        var deleteFolder = new Command("Delete", () =>
        {
            if (_session.Current is { Parent: not null } folder)
            {
                Delete([folder.Path]);
            }
        }) { Icon = Icons.Trash, Gesture = _delete.Gesture, CanExecute = HasFolder };
        tree.Commands.Add(deleteFolder);
        tree.ContextMenu(() => new Menu(new MenuItem(_newFolder), new MenuSeparator(), new MenuItem(renameFolder), new MenuItem(deleteFolder)));

        way.DropOnItems<FileSet>((e, folder, set) => Over(e, folder, set), (e, folder, set) => Drop(e, folder, set));
        way.DropOnItems<FileList>((e, folder, list) => Over(e, folder, list), (e, folder, list) => Drop(e, folder, list));

        bool HasFolder() => _session.Current is { Parent: not null };
    }

    public MenuBarItem CreateFileMenu() => new("File", new MenuItem(_newFolder), new MenuSeparator(), new MenuItem(_rename), new MenuItem(_delete), new MenuSeparator(), new MenuItem(_show));

    public MenuBarItem CreateEditMenu() => new("Edit", new MenuItem(_undo), new MenuSeparator(), new MenuItem(_cut), new MenuItem(_copy), new MenuItem(_paste));

    /// <summary>The user has written another name for a file in the list.</summary>
    public void Rename(FileEntry entry, string name)
    {
        // The new name is there at once. Before the disk has it, nobody can tell the two apart but when it fails.
        _session.View.ShowName(entry.Id, name);
        FollowRename(Changes.Rename(entry.Path, name), () => _session.View.ShowName(entry.Id, entry.Name));
    }

    private static async void FollowRename(BackgroundTask task, Action giveBack)
    {
        if (await task.Completion != BackgroundTaskState.Done)
        {
            giveBack();
        }
    }

    private bool HasSelected() => !_session.View.Selection.IsEmpty;

    private Menu CreateMenu() => HasSelected()
        ? new Menu(new MenuItem(_cut), new MenuItem(_copy), new MenuItem(_paste), new MenuSeparator(), new MenuItem(_rename), new MenuItem(_delete), new MenuSeparator(), new MenuItem(_newFolder), new MenuItem(_show))
        : new Menu(new MenuItem(_newFolder), new MenuItem(_paste));

    private void CreateFolder()
    {
        if (_session.Current is { } folder)
        {
            _namesNext = Changes.CreateFolder(folder.Path);
        }
    }

    private void Rename(Folder folder, string name) => FollowRename(Changes.Rename(folder.Path, name), static () => { });

    private void Delete(IReadOnlyList<string> paths)
    {
        if (paths.Count > 0)
        {
            Changes.Delete(paths);
        }
    }

    private async void ShowInFolder()
    {
        if (_session.View.GetSelected() is not [var entry])
        {
            return;
        }

        if (_session.Source.GetLocalPath(entry.Path) is not { } path || _application.Launcher is not { } launcher)
        {
            Toast.Show(_window, "This disk is only played, so no other app can show its files.");
        }
        else if (!await launcher.ShowInFolderAsync(new FileGrant(path)))
        {
            Toast.Show(_window, $"No app shows {entry.Name}.");
        }
    }

    /// <summary>A work has ended, so the folders are read again, and what is new is selected.</summary>
    private void OnEnded(WorkRun run, BackgroundTask task)
    {
        _session.RefreshAll();
        var names = run.Placed.Where(path => Path.GetDirectoryName(path) == _session.Current?.Path).Select(static path => Path.GetFileName(path)!).ToArray();
        if (task == _namesNext && names is [var name])
        {
            _files.RenameWhenThere(name);
        }
        else if (names.Length > 0)
        {
            _session.View.SelectWhenThere(names);
        }

        var trashed = run.Steps.Count(static step => step is UndoStep.Trashed);
        if (run.Notes.Count > 0)
        {
            Toast.Show(_window, string.Join('\n', run.Notes.Take(3)));
        }
        else if (trashed > 0 && run.Placed.Count == 0)
        {
            Toast.Show(_window, $"{FileTexts.GetCount(trashed, "item is", "items are")} in the trash", _undo);
        }
    }

    private DragData? CreateDrag(IReadOnlyList<FileEntry> entries) => CreateDrag([.. entries.Select(static entry => entry.Path)], _session.Current);

    private DragData? CreateDrag(IReadOnlyList<Folder> folders)
        => folders.Any(static folder => folder.Parent is null) ? null : CreateDrag([.. folders.Select(static folder => folder.Path)], folders is [var folder] ? folder.Parent : null);

    private DragData CreateDrag(IReadOnlyList<string> paths, Folder? folder)
    {
        var isTogether = folder is not null && paths.All(path => Path.GetDirectoryName(path) == folder.Path);
        var set = new FileSet(paths, isTogether ? folder!.Path : null, folder?.Number?.Disk);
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
            e.Effect = set.Disk is { } disk && !target.IsLink && target.Number?.Disk == disk ? DropEffect.Move : DropEffect.Copy;
        }

        // The work itself asks the disk. This is only for the sign at the pointer.
        var path = target.Path;
        if ((e.Effect == DropEffect.Move && set.Folder == path) || set.Paths.Any(dragged => path == dragged || path.StartsWith(dragged + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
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
            Toast.Show(_window, _session.Source.GetPath(Path.GetTempPath()) is null ? "This disk is only played, so no file of the computer can come here." : "Some of these files have no place on this computer.");
            return;
        }

        Changes.Transfer(paths, target.Path, e.Effect == DropEffect.Move);
    }
}
