// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Editor.Model;
using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Hosting;

namespace Editor.Views;

/// <summary>The documents of the window: which pane shows which text, and what becomes of a text when its last pane has gone.</summary>
internal sealed class EditorDocuments : IDisposable
{
    // A pane is named after the number of its document, and not after its file, which can get another name.
    private const string TextPrefix = "text:";
    private const string ChangesPrefix = "changes:";
    private const double LeastWidth = 240;

    private readonly EditorContext _context;
    private readonly EditorSession _session;
    private readonly DockView _dock;
    private readonly Action<string> _reveal;
    private readonly Dictionary<DockKey, (DockPane Pane, FileView View)> _views = [];
    private readonly State<FileView?> _active = new(null);
    private readonly Dictionary<string, DifferenceView> _changes = new(StringComparer.Ordinal);
    private readonly State<DifferenceView?> _activeChanges = new(null);
    private readonly BindableList<OpenDocument> _closed = [];
    private readonly IDisposable _follower;

    /// <summary>Initializes a new instance of the <see cref="EditorDocuments"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="dock">Where they are.</param>
    /// <param name="reveal">Shows a file or a folder in the tree.</param>
    public EditorDocuments(EditorContext context, DockView dock, Action<string> reveal)
    {
        (_context, _session, _dock, _reveal) = (context, context.Session, dock, reveal);
        _session.Removed += Remove;
        _dock.Changed += OnChanged;
        _follower = Dispatcher.Current.Follow(() => _dock.ActiveDocument, _ => FindActive());
    }

    /// <summary>Called after a text was closed.</summary>
    public event Action<OpenText>? Closed;

    /// <summary>Gets the text in which the keys work, or have worked last, or <see langword="null"/>. It stays the same while a tool has the keyboard.</summary>
    public FileView? Active => _active.Value;

    /// <summary>Gets the changes in the active tab, or <see langword="null"/> when it is another one.</summary>
    public DifferenceView? ActiveChanges => _activeChanges.Value;

    /// <summary>Gets whether nothing is open.</summary>
    public bool IsEmpty => !Keys.Any();

    /// <summary>Gets whether a tab was closed that can come back.</summary>
    public bool HasClosed => _closed.Count > 0;

    /// <summary>Gets the panes with a text, in the order of the layout.</summary>
    public IEnumerable<DockKey> Keys => _dock.Layout.Items.Where(item => !item.IsClosed && Find(item.Key) is { IsThere: true }).Select(static item => item.Key);

    /// <summary>Makes a pane, or <see langword="null"/> when nothing is behind the name any more.</summary>
    /// <param name="key">The name.</param>
    public DockPane? Create(DockKey key)
    {
        if (key.Name.StartsWith(ChangesPrefix, StringComparison.Ordinal))
        {
            var way = key.Name[ChangesPrefix.Length..];
            return new DockPane($"{VisibleText.Of(way[(way.LastIndexOf('/') + 1)..])}, changes", () => GetChanges(way).Visual) { IsDocument = true, Icon = Icons.Branch, Tint = FileKind.Get(way).Hue };
        }

        if (Find(key) is not { IsThere: true } document)
        {
            return null;
        }

        DockPane pane = null!;
        return pane = new DockPane("", () =>
        {
            var view = GetView(pane);
            pane.FocusTarget = view.Editor;
            return view.Visual;
        })
        {
            IsDocument = true,
            HasSeveralViews = true,
            MinWidth = LeastWidth,
        }.Title(() => VisibleText.Of(document.Name)).Icon(() => document.Kind.Sign).Tint(() => document.Kind.Hue).IsChanged(() => document.Text is { IsChanged: true });
    }

    /// <summary>Gets the document of a pane, or <see langword="null"/>.</summary>
    public OpenDocument? Find(DockKey key) => key.Name.StartsWith(TextPrefix, StringComparison.Ordinal) && int.TryParse(key.Name.AsSpan(TextPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? _session.FindDocument(id) : null;

    /// <summary>Gets the name of a pane.</summary>
    /// <param name="document">Its document.</param>
    /// <param name="view">The number of the view.</param>
    public static DockKey GetKey(OpenDocument document, int view = 0) => new(string.Create(CultureInfo.InvariantCulture, $"{TextPrefix}{document.Id}"), view);

    /// <summary>Opens a text where it is already, or in the group in which somebody works.</summary>
    /// <param name="text">The text.</param>
    /// <param name="stays">Whether its tab stays when the next one is opened.</param>
    /// <param name="takesFocus">Whether the keyboard goes to it.</param>
    public FileView Open(OpenText text, bool stays, bool takesFocus)
    {
        var document = _session.GetDocument(text);
        return Show(FindKey(document) ?? GetKey(document), stays, takesFocus, DockPlace.Documents);
    }

    /// <summary>Opens the active text a second time, at the right side of itself.</summary>
    public FileView? OpenBeside()
    {
        if (_dock.ActiveDocument is not { } pane || Find(pane.Key) is not { } document || Active is not { } active)
        {
            return null;
        }

        var number = pane.Key.View;
        do
        {
            number++;
        }
        while (_dock.Layout.Find(GetKey(document, number)) is not null);
        document.Places[number] = (active.Editor.Line, active.Editor.Column);
        return Show(GetKey(document, number), stays: true, takesFocus: true, DockPlace.Beside(pane.Key, DockSide.Right));
    }

    /// <summary>Opens the tab again that was closed last.</summary>
    public void OpenClosed()
    {
        if (_closed is [.., var document])
        {
            _closed.RemoveAt(_closed.Count - 1);
            Open(_session.Read(document), stays: true, takesFocus: true);
        }
    }

    /// <summary>Shows what is different in a file.</summary>
    /// <param name="change">The file.</param>
    public void OpenChanges(GitChange change)
        => _dock.Show(new DockItem(new DockKey(ChangesPrefix + change.Way)) { IsPreview = true }, DockPlace.Documents, takesFocus: false);

    /// <summary>The tab of the active text stays when the next one is opened.</summary>
    public void Keep()
    {
        if (_dock.ActiveDocument is { } pane && _dock.Layout.Find(pane.Key) is { IsPreview: true } item)
        {
            _dock.Layout = _dock.Layout.WithItem(item with { IsPreview = false });
        }
    }

    /// <summary>Takes all away that has no changes, because another folder opens. Nobody knows yet whether a text has some whose save still runs, so it stays.</summary>
    public void CloseUnchanged()
        => _dock.Layout = _dock.Layout.Items.Where(item => _dock.Layout.SideOf(item.Key) is null && _dock.Find(item.Key) is { IsDocument: true, IsChanged: false } && Find(item.Key)?.Text is not { IsSaving: true }).Aggregate(_dock.Layout, static (layout, item) => layout.Remove(item.Key));

    /// <summary>Takes a document away without a question.</summary>
    /// <param name="document">The document.</param>
    public void Remove(OpenDocument document)
        => _dock.Layout = _dock.Layout.Items.Where(item => Find(item.Key) == document).Aggregate(_dock.Layout, static (layout, item) => layout.Remove(item.Key));

    /// <summary>Gets the texts that nobody sees any more once some panes have gone.</summary>
    /// <param name="panes">The panes.</param>
    public OpenText[] GetLast(IReadOnlyList<DockPane> panes)
        => [.. panes.Select(pane => Find(pane.Key)?.Text).OfType<OpenText>().Distinct().Where(text => Keys.All(key => Find(key)?.Text != text || panes.Any(pane => pane.Key == key)))];

    /// <summary>Gets what the next start has to know.</summary>
    /// <param name="hasPlaces">Whether it reads the places of the carets, which change with each key.</param>
    public IEnumerable<KnownTab> GetKnown(bool hasPlaces)
    {
        foreach (var key in Keys)
        {
            var document = Find(key)!;
            if (document.Path is null && document.Text is not { IsChanged: true })
            {
                continue;
            }

            var (line, column) = !hasPlaces ? (1, 1)
                : _views.TryGetValue(key, out var known) && !known.View.Text.Document.IsLoading ? (known.View.Editor.Line, known.View.Editor.Column)
                : document.Places.GetValueOrDefault(key.View, (1, 1));
            yield return new KnownTab(document.Id, key.View, document.Path, hasPlaces && document.Text is { } text ? _session.GetKeptId(text) : null, line, column);
        }
    }

    /// <summary>Goes to a place in a view, as soon as its text is there.</summary>
    public static async Task GoToAsync(FileView view, int line, int column)
    {
        try
        {
            await view.Text.Document.Loading;
            view.Editor.GoTo(Math.Clamp(line, 1, view.Text.Document.LineCount), Math.Max(1, column));
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception) || exception is InvalidDataException or OperationCanceledException)
        {
            // The view says why it cannot be read.
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _follower.Dispose();
        _dock.Changed -= OnChanged;
        _session.Removed -= Remove;
        foreach (var (_, view) in _views.Values)
        {
            view.Dispose();
        }

        _views.Clear();
    }

    private FileView Show(DockKey key, bool stays, bool takesFocus, DockPlace place)
    {
        _dock.Show(new DockItem(key) { IsPreview = !stays }, place, takesFocus);

        // Who has opened it goes on with the view now, and not with the next frame.
        FindActive();
        return GetView(_dock.Find(key)!);
    }

    /// <summary>Finds the view of a document that was used last.</summary>
    private DockKey? FindKey(OpenDocument document)
    {
        foreach (var key in _dock.Layout.Recent.Concat(Keys))
        {
            if (Find(key) == document && _dock.Layout.Find(key) is { IsClosed: false })
            {
                return key;
            }
        }

        return null;
    }

    private void FindActive()
    {
        var pane = _dock.ActiveDocument;
        _active.Value = pane is not null && Find(pane.Key) is { IsThere: true } ? GetView(pane) : null;
        _activeChanges.Value = pane is not null && pane.Key.Name.StartsWith(ChangesPrefix, StringComparison.Ordinal) ? GetChanges(pane.Key.Name[ChangesPrefix.Length..]) : null;
    }

    private DifferenceView GetChanges(string way)
    {
        if (!_changes.TryGetValue(way, out var view))
        {
            _changes.Add(way, view = new DifferenceView(_context, way));
        }

        return view;
    }

    private FileView GetView(DockPane pane)
    {
        if (_views.TryGetValue(pane.Key, out var known))
        {
            // One that was closed and is open again before anybody has heard of it.
            _views[pane.Key] = (pane, known.View);
            return known.View;
        }

        var document = Find(pane.Key)!;
        var view = new FileView(_context, _session.Read(document), _reveal);
        _views.Add(pane.Key, (pane, view));
        if (document.Places.TryGetValue(pane.Key.View, out var place))
        {
            _ = GoToAsync(view, place.Line, place.Column);
        }

        return view;
    }

    private void OnChanged(DockChange change)
    {
        var key = change.Pane.Key;
        if (change.Kind == DockChangeKind.Closed && key.Name.StartsWith(ChangesPrefix, StringComparison.Ordinal))
        {
            _changes.Remove(key.Name[ChangesPrefix.Length..]);
            return;
        }

        if (change.Kind != DockChangeKind.Closed || Find(key) is not { } document || _dock.Layout.Find(key) is { IsClosed: false })
        {
            return;
        }

        if (_views.Remove(key, out var known))
        {
            if (!known.View.Text.Document.IsLoading)
            {
                document.Places[key.View] = (known.View.Editor.Line, known.View.Editor.Column);
            }

            known.View.Dispose();
        }

        if (Keys.Any(other => Find(other) == document))
        {
            return;
        }

        var text = document.Text;
        _session.Close(document);
        if (document.IsThere)
        {
            _closed.Remove(document);
            _closed.Add(document);
        }

        if (text is not null)
        {
            Closed?.Invoke(text);
        }
    }
}
