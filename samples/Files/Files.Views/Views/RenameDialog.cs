// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Files.Views;

/// <summary>Asks for the new names of several files, and shows each of them before anything happens.</summary>
internal sealed class RenameDialog
{
    private const double Width = 440;
    private const double RowHeight = 42;

    // What the dialog has around its content.
    private const double Side = 16;

    private readonly FilesContext _context;
    private readonly IReadOnlyList<FileEntry> _files;
    private readonly State<NameChange> _change = new(NameChange.Number);
    private readonly State<string> _name;
    private readonly TextBox _nameBox;
    private readonly State<int> _start = new(1);
    private readonly State<string> _find = new("");
    private readonly State<string> _with = new("");
    private readonly State<string> _before = new("");
    private readonly State<string> _after = new("");
    private readonly State<HashSet<string>> _others = new([]);
    private readonly BindableList<NewName> _names;
    private readonly State<(int New, int Wrong)> _count = new(default);

    /// <summary>Initializes a new instance of the <see cref="RenameDialog"/> class.</summary>
    /// <param name="context">What the views share.</param>
    /// <param name="files">The files, in the order of their numbers.</param>
    /// <param name="folder">The name of the open folder.</param>
    public RenameDialog(FilesContext context, IReadOnlyList<FileEntry> files, string folder)
    {
        (_context, _files) = (context, files);
        _name = new State<string>(NameRule.FindName(files, folder));
        _nameBox = CreateText("Name", _name);
        _names = new BindableList<NewName>(Apply());
    }

    /// <summary>Shows the dialog, and waits for the answer.</summary>
    /// <returns>The paths and the new names, or <see langword="null"/> when the user wants none.</returns>
    public async Task<IReadOnlyList<(string Path, string Name)>?> AskAsync()
    {
        using var follower = new Follower<IReadOnlyList<NewName>>(Apply, Show).Start();
        ReadOthers();
        var rename = new DialogButton("Rename") { IsMain = true, CanChoose = () => _count.Value is { New: > 0, Wrong: 0 } };
        var answer = new Dialog($"Rename {FileTexts.GetCount(_files.Count, "item", "items")}", CreateContent(), rename, DialogButton.Cancel).ShowAsync(_context.Window);

        // Not the choice above it: most write a name and are done.
        _nameBox.Focus();
        _nameBox.SelectAll();
        return await answer == rename ? [.. _names.Select(static name => (name.File.Path, name.Name))] : null;
    }

    private IReadOnlyList<NewName> Apply()
        => new NameRule { Change = _change.Value, Name = _name.Value, Start = _start.Value, Find = _find.Value, With = _with.Value, Before = _before.Value, After = _after.Value }.Apply(_files, _others.Value);

    private void Show(IReadOnlyList<NewName> names)
    {
        for (var i = 0; i < names.Count; i++)
        {
            if (_names[i] != names[i])
            {
                _names[i] = names[i];
            }
        }

        _count.Value = (names.Count(static name => name.IsNew), names.Count(static name => name.Problem is not null));
    }

    /// <summary>Reads which names are taken. On a slow disk the dialog is there before that, and the disk itself never replaces a file.</summary>
    private async void ReadOthers()
    {
        var (source, folders) = (_context.Session.Source, _files.Select(static file => file.Folder).Distinct().ToArray());
        try
        {
            _others.Value = await DiskThread.Run(() => folders.SelectMany(folder => source.Read(folder, new EntryTable(folder))).Select(static entry => FileNames.GetLike(entry.Path)).ToHashSet());
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            // The work itself says what is wrong with the disk.
        }
    }

    private Grid CreateContent()
    {
        var ways = new SegmentedControl<NameChange>(_change, static change => new TextBlock(change switch
        {
            NameChange.Number => "Name and number",
            NameChange.Replace => "Replace a text",
            _ => "Add a text",
        }), NameChange.Number, NameChange.Replace, NameChange.Add) { Name = "How" };
        var list = new ListView<NewName, long>(_names, static name => name.File.Id, name => new VStack(
            new TextBlock(() => name.Value.Name) { Kind = TextKind.Label, MaxLines = 1, Trimming = TextTrimming.End }.Color(() => name.Value.IsNew ? ThemeColor.Ink : ThemeColor.InkSoft),
            new HStack(
                new Icon(Icons.Warning) { Color = ThemeColor.Fault }.IsVisible(() => name.Value.Problem is not null),
                new TextBlock(() => name.Value.Problem ?? (name.Value.IsNew ? $"was {name.Value.File.Name}" : "stays")) { Kind = TextKind.Caption, MaxLines = 1, Trimming = TextTrimming.End }.Color(() => name.Value.Problem is null ? ThemeColor.InkFaint : ThemeColor.Fault)) { Spacing = 5 })
            { VerticalAlignment = VerticalAlignment.Center })
        {
            Name = "New names",
            ItemText = static name => name.Name,
            SelectionMode = SelectionMode.None,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        }.RowHeight(() => RowHeight * _context.TextScale).Height(() => Math.Min(5, _files.Count) * RowHeight * _context.TextScale + 8);

        return new Grid { RowSpacing = 14 }
            .Columns(Track.Share(1))
            .Rows(Track.Auto, Track.Auto, Track.Auto, Track.Auto)
            .Cell(0, 0, ways)
            .Cell(1, 0, new VStack(
                CreatePair(CreateField("Name", _nameBox), CreateField("First number", new NumberBox<int>(_start) { Name = "First number", Minimum = 0, Maximum = 999_999, HorizontalAlignment = HorizontalAlignment.Stretch })).IsVisible(() => _change.Value == NameChange.Number),
                CreatePair(CreateField("Find", CreateText("Find", _find)), CreateField("Replace with", CreateText("Replace with", _with))).IsVisible(() => _change.Value == NameChange.Replace),
                CreatePair(CreateField("Before the name", CreateText("Before the name", _before)), CreateField("After the name", CreateText("After the name", _after))).IsVisible(() => _change.Value == NameChange.Add)) { HorizontalAlignment = HorizontalAlignment.Stretch })
            .Cell(2, 0, list)
            .Cell(3, 0, new TextBlock(() => _count.Value switch
            {
                { Wrong: > 0 and var wrong } => $"{FileTexts.GetCount(wrong, "name is", "names are")} not possible.",
                { New: 0 } => "No name changes.",
                var (count, _) => $"{FileTexts.GetCount(count, "name changes", "names change")}. The endings stay.",
            }) { Kind = TextKind.Caption }.Color(() => _count.Value.Wrong > 0 ? ThemeColor.Fault : ThemeColor.InkSoft))
            .Width(() => Math.Min(Width * _context.TextScale, _context.Window.Size.Width - (2 * Side)));
    }

    private static Grid CreatePair(Visual first, Visual second) => new Grid { ColumnSpacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch }.Columns(Track.Share(1), Track.Share(1)).Cell(0, 0, first).Cell(0, 1, second);

    private static TextBox CreateText(string name, State<string> text) => new TextBox { Name = name, HorizontalAlignment = HorizontalAlignment.Stretch }.Text(text);

    private static VStack CreateField(string label, Visual field) => new(new TextBlock(label) { Kind = TextKind.Caption, Color = ThemeColor.InkSoft }, field) { Spacing = 5, HorizontalAlignment = HorizontalAlignment.Stretch };
}
