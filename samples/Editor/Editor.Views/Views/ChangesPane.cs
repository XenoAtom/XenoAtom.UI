// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Editor.Views;

/// <summary>The files that are not as in the last commit. Git is asked once somebody sees the pane, and again after each save.</summary>
internal sealed class ChangesPane
{
    private const double RowHeight = 44;

    private readonly EditorContext _context;
    private readonly BindableList<GitChange> _rows = [];

    /// <summary>Initializes a new instance of the <see cref="ChangesPane"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="open">Shows a file, and says whether somebody wants the file itself and not only what is different.</param>
    public ChangesPane(EditorContext context, Action<GitChange, bool> open)
    {
        _context = context;
        var session = context.Session;
        List = new ListView<GitChange, string>(_rows, static change => change.Way)
        {
            ItemContent = (item, _) => CreateRow(item),
            Name = "Changes",
            ItemText = static change => VisibleText.Of($"{change.Way}, {GetWord(change.Kind)}"),
            SelectionMode = SelectionMode.One,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            EmptyContent = () => new TextBlock(() => session.Changes is not { } changes ? "" : changes.Error is { } error ? VisibleText.OfLines(error) : changes.Status is null ? "Asking git…" : "All files are as in the last commit") { Color = ThemeColor.InkSoft, Wrapping = TextWrapping.Wrap, Margin = new InsetsF64(12, 8) },
        }.RowHeight(() => RowHeight * context.TextScale);
        List.OnSelectionChanged(_ =>
        {
            if (List.TryGetCurrent(out var change) && List.Selection.Contains(change.Way))
            {
                open(change, false);
            }
        });
        List.OnActivated(e => open(e.Value, true));
        Tools = Button.IconOnly(new Command("Ask git again", () => { _ = session.Changes?.RefreshAsync(); }) { Icon = Icons.Sync }).Kind(ButtonKind.Quiet);

        // A visual watches only while it is there, so nobody asks git for a pane that nobody sees.
        List.Watch(() => (session.Changes, context.Window.IsActive, session.Texts.Count(static text => text.IsChanged), session.Run?.State), static state => _ = state.Changes?.RefreshAsync());
        List.Watch(() => session.Changes?.Status, status => Show(status?.Changes ?? []));
    }

    /// <summary>Gets the list.</summary>
    public ListView<GitChange, string> List { get; }

    /// <summary>Gets what stands beside its tab.</summary>
    public Visual Tools { get; }

    /// <summary>Gets a word for what has happened to a file.</summary>
    public static string GetWord(GitChangeKind kind) => kind switch
    {
        GitChangeKind.Added => "added",
        GitChangeKind.Deleted => "deleted",
        GitChangeKind.Renamed => "renamed",
        GitChangeKind.New => "new",
        GitChangeKind.Conflict => "conflict",
        _ => "changed",
    };

    // The rows that stay keep their place and what somebody has chosen.
    private void Show(IReadOnlyList<GitChange> changes)
    {
        for (var i = 0; i < changes.Count; i++)
        {
            while (i < _rows.Count && string.CompareOrdinal(_rows[i].Way, changes[i].Way) < 0)
            {
                _rows.RemoveAt(i);
            }

            if (i == _rows.Count || _rows[i].Way != changes[i].Way)
            {
                _rows.Insert(i, changes[i]);
            }
            else if (_rows[i] != changes[i])
            {
                _rows[i] = changes[i];
            }
        }

        while (_rows.Count > changes.Count)
        {
            _rows.RemoveAt(_rows.Count - 1);
        }
    }

    private EdgeLayout CreateRow(State<GitChange> row)
    {
        var name = new Computed<string>(() => row.Value.Way[(row.Value.Way.LastIndexOf('/') + 1)..]);
        var folder = new Computed<string>(() => row.Value.Way.LastIndexOf('/') is > 0 and var end ? row.Value.Way[..end] : "");
        return new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
            .Left(Drawing.ForKind(_context, () => FileKind.Get(name.Value)).VerticalAlignment(VerticalAlignment.Center))
            .Right(new TextBlock(() => GetWord(row.Value.Kind)) { Kind = TextKind.Caption, VerticalAlignment = VerticalAlignment.Center, Margin = new InsetsF64(10, 0, 4, 0) }.Color(() => GetHue(row.Value.Kind)))
            .Center(new VStack(
                new TextBlock(() => VisibleText.Of(name.Value)) { Kind = TextKind.LabelStrong, MaxLines = 1, Trimming = TextTrimming.Middle },
                new TextBlock(() => VisibleText.Of(folder.Value)) { Kind = TextKind.Caption, Color = ThemeColor.InkFaint, MaxLines = 1, Trimming = TextTrimming.Middle }.IsVisible(() => folder.Value.Length > 0)) { Margin = new InsetsF64(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center })
            .Tooltip(() => VisibleText.Of(row.Value.Way));
    }

    private static ThemeColor GetHue(GitChangeKind kind) => kind switch
    {
        GitChangeKind.Added or GitChangeKind.New => ThemeColor.Ok,
        GitChangeKind.Deleted or GitChangeKind.Conflict => ThemeColor.Fault,
        GitChangeKind.Renamed => ThemeColor.Signal,
        _ => ThemeColor.Caution,
    };
}
