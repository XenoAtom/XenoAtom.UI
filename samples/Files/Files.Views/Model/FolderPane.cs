// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI;

namespace Files.Model;

/// <summary>One place of the window that shows a folder: which one is open, its files, and the way that somebody has gone. A tab has one or two of them. All of it belongs to the UI thread.</summary>
public sealed class FolderPane
{
    // With fewer of them a list says more.
    private const int FewPictures = 4;

    private readonly FilesSession _session;
    private readonly State<Folder?> _current = new(null);
    private readonly BindableList<Visit> _back = [];
    private readonly BindableList<Visit> _forward = [];
    private readonly State<FolderLook> _look = new(FolderLook.Plain);

    // Whether the look follows from what the folder has in it, and the first files are not there yet.
    private bool _looksForItself;

    internal FolderPane(FilesSession session, FolderView view)
    {
        (_session, View) = (session, view);
        view.Filled += OnFilled;
    }

    /// <summary>Gets or sets how the folder is shown. What somebody chooses here is kept for the folder.</summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public FolderLook Look
    {
        get => _look.Value;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value == _look.Peek())
            {
                return;
            }

            _looksForItself = false;
            SetLook(value);
            if (_current.Peek() is { } folder)
            {
                _session.SetLook(folder, value);
            }
        }
    }

    /// <summary>Gets the disk with all folders.</summary>
    public FilesSession Session => _session;

    /// <summary>Gets the open folder, or <see langword="null"/> before the first one.</summary>
    public Folder? Current => _current.Value;

    /// <summary>Gets the files of the open folder.</summary>
    public FolderView View { get; }

    /// <summary>Gets whether there is a folder to go back to.</summary>
    public bool CanGoBack => _back.Count > 0;

    /// <summary>Gets whether somebody has gone back.</summary>
    public bool CanGoForward => _forward.Count > 0;

    /// <summary>Gets whether there is a folder around the open one.</summary>
    public bool CanGoUp => _current.Value is { } folder && (folder.Parent is not null || (Path.GetDirectoryName(folder.Path) is { Length: > 0 } path && _session.Places.Any(place => FilesSession.IsIn(path, place.Path))));

    /// <summary>Gets <see cref="Current"/>, and nobody hears of a change.</summary>
    internal Folder? OpenFolder => _current.Peek();

    /// <summary>Opens a folder.</summary>
    /// <param name="folder">The folder.</param>
    public void Open(Folder folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        if (!_session.HasEnded && folder != _current.Peek())
        {
            Remember(_back);
            _forward.Clear();
            Show(folder, []);
        }
    }

    /// <summary>Opens the folder from before.</summary>
    public void GoBack() => Go(_back, _forward);

    /// <summary>Opens the folder from which somebody has gone back.</summary>
    public void GoForward() => Go(_forward, _back);

    /// <summary>Opens the folder around the open one, and selects this one in it.</summary>
    public async Task GoUpAsync()
    {
        if (_current.Peek() is not { } folder)
        {
            return;
        }

        var name = Path.GetFileName(folder.Path);
        if (folder.Parent is { } parent)
        {
            Open(parent);
        }
        else if (Path.GetDirectoryName(folder.Path) is { Length: > 0 } path)
        {
            // The folder of the user is a place of its own, and there is still something around it.
            await GoToAsync(path);
        }

        View.SelectWhenThere([name]);
    }

    /// <summary>Opens a folder by its path.</summary>
    /// <param name="path">What somebody has written.</param>
    /// <returns>What is wrong with it, or <see langword="null"/>.</returns>
    public async Task<string?> GoToAsync(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        path = path.Trim();
        var home = _session.Places.FirstOrDefault(static place => place.Place == PlaceKind.Home);
        if (path == "~" || path.StartsWith("~/", StringComparison.Ordinal) || path.StartsWith("~\\", StringComparison.Ordinal))
        {
            path = home is null ? path : Path.Join(home.Path, path.AsSpan(1));
        }

        if (!Path.IsPathRooted(path))
        {
            return "Write the whole path, from the disk on.";
        }

        path = Path.GetFullPath(path);
        try
        {
            // It can be a link to a folder. So the reading says whether it is one.
            await DiskThread.Run(() => _session.Source.Read(path, new EntryTable(path)).Any());
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            return VisibleText.OfLines(exception.Message);
        }

        if (_session.Find(path) is not { } folder)
        {
            return "This belongs to no disk that the app knows.";
        }

        Open(folder);
        return null;
    }

    /// <summary>The open folder has gone, and the next one around it opens. No way leads back to what is not there.</summary>
    internal void Leave(Folder folder, Folder around)
    {
        Show(around, []);
        foreach (var visits in (BindableList<Visit>[])[_back, _forward])
        {
            for (var i = visits.Count - 1; i >= 0; i--)
            {
                if (folder.IsAround(visits[i].Folder) || visits[i].Folder == around)
                {
                    visits.RemoveAt(i);
                }
            }
        }
    }

    private void Go(BindableList<Visit> from, BindableList<Visit> to)
    {
        if (from.Count == 0)
        {
            return;
        }

        var visit = from[^1];
        from.RemoveAt(from.Count - 1);
        Remember(to);
        Show(visit.Folder, visit.Selected);
    }

    private void Remember(BindableList<Visit> visits)
    {
        if (_current.Peek() is { } folder)
        {
            visits.Add(new Visit(folder, [.. View.GetSelected().Select(static entry => entry.Name)]));
        }
    }

    private void Show(Folder folder, ImmutableArray<string> selected)
    {
        _current.Value = folder;
        View.Leave();
        View.Filter = View.Filter with { Term = "", Type = null, IsRecent = false, IsLarge = false };
        _looksForItself = folder.Look is null && folder.Place is null or PlaceKind.Desktop or PlaceKind.Documents;
        SetLook(folder.Look ?? folder.Place switch
        {
            PlaceKind.Pictures or PlaceKind.Films => FolderLook.Pictures,
            PlaceKind.Downloads => FolderLook.Newest,
            _ => FolderLook.Plain,
        });
        View.Show(_session.Follow(this));
        View.SelectWhenThere(selected);
    }

    /// <summary>The day has changed, or the pane is new.</summary>
    internal void UpdateDates()
    {
        var dates = _session.Dates;
        View.Filter = View.Filter with { Recent = dates.LastDays };
        View.Order = View.Order with { Dates = dates };
    }

    private void SetLook(FolderLook look)
    {
        _look.Value = look;
        View.Order = View.Order with { Column = look.Column, IsDescending = look.IsDescending, Group = look.Group };
    }

    // A folder with mostly pictures or films shows them. It is decided once, so that nothing jumps while somebody looks at it.
    private void OnFilled()
    {
        if (_looksForItself)
        {
            _looksForItself = false;
            if (View.Summary is { Count: >= FewPictures } summary && summary.GetMain() is FileType.Picture or FileType.Film)
            {
                SetLook(FolderLook.Pictures);
            }
        }
    }

    /// <summary>A folder that was open, and what was selected in it.</summary>
    private readonly record struct Visit(Folder Folder, ImmutableArray<string> Selected);
}
