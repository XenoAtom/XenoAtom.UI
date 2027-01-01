// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Editor.Views;

/// <summary>All that is wrong: in the open texts while somebody writes, and what the last build or test has found.</summary>
internal sealed class ProblemPane : IDisposable
{
    private const double RowHeight = 28;

    private readonly EditorContext _context;
    private readonly BindableList<Row> _rows = [];
    private readonly IDisposable _follower;

    /// <summary>Initializes a new instance of the <see cref="ProblemPane"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="open">Goes to a problem, and says whether the keyboard goes there too.</param>
    public ProblemPane(EditorContext context, Action<Row, bool> open)
    {
        _context = context;
        List = new ListView<Row, int>(_rows, static row => row.Index)
        {
            ItemContent = (item, _) => CreateRow(item),
            Name = "Problems",
            ItemText = static row => VisibleText.Of($"{GetName(row)}, {row.Text}{(row.Name is { } name ? $", {name}, line {row.Line}" : "")}"),
            SelectionMode = SelectionMode.One,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            EmptyContent = static () => new TextBlock("Nothing is wrong in the open files") { Color = ThemeColor.InkSoft, Margin = new InsetsF64(12, 8) },
        }.RowHeight(() => RowHeight * context.TextScale);
        List.OnSelectionChanged(_ =>
        {
            if (List.TryGetCurrent(out var row) && List.Selection.Contains(row.Index))
            {
                open(row, false);
            }
        });
        List.OnActivated(e => open(e.Value, true));
        _follower = Dispatcher.Current.Follow<Row[]>(() => [.. GetRows(context.Session)], Show);
    }

    /// <summary>Gets the list.</summary>
    public ListView<Row, int> List { get; }

    /// <summary>Gets how many errors there are.</summary>
    public int ErrorCount => _rows.Count(static row => !row.IsWarning);

    /// <summary>Gets how many warnings there are.</summary>
    public int WarningCount => _rows.Count(static row => row.IsWarning);

    /// <inheritdoc/>
    public void Dispose() => _follower.Dispose();

    /// <summary>Gets the errors first, and in each half those of the open texts first.</summary>
    private static IEnumerable<Row> GetRows(EditorSession session)
    {
        var written = session.Texts.SelectMany(static text => text.Problems.Items).Select(static found => new Row(0, found.Problem.Text, null, found.Problem.IsWarning, found.Text.Name, found.Line, found.Column) { Source = found.Text });
        var found = session.Run?.Problems.Select(static problem => new Row(0, problem.Text, problem.Code, problem.IsWarning, Path.GetFileName(problem.Path), problem.Line, problem.Column) { Path = problem.Path }) ?? [];
        return written.Concat(found).OrderBy(static row => row.IsWarning).Select(static (row, index) => row with { Index = index });
    }

    // While somebody writes, most lines stay the same, and the list with them.
    private void Show(Row[] found)
    {
        for (var i = 0; i < found.Length; i++)
        {
            if (i == _rows.Count)
            {
                _rows.Add(found[i]);
            }
            else if (_rows[i] != found[i])
            {
                _rows[i] = found[i];
            }
        }

        while (_rows.Count > found.Length)
        {
            _rows.RemoveAt(_rows.Count - 1);
        }
    }

    private EdgeLayout CreateRow(State<Row> row) => new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
        .Left(new Icon(Icons.Error).Data(() => row.Value.IsWarning ? Icons.Warning : Icons.Error).Color(() => row.Value.IsWarning ? ThemeColor.Caution : ThemeColor.Fault).VerticalAlignment(VerticalAlignment.Center))
        .Right(new HStack(
            Drawing.ForKind(_context, () => FileKind.Get(row.Value.Name ?? "")).VerticalAlignment(VerticalAlignment.Center),
            new TextBlock(() => VisibleText.Of($"{row.Value.Name}:{row.Value.Line}")) { Color = ThemeColor.InkSoft, VerticalAlignment = VerticalAlignment.Center }) { Spacing = 7, Margin = new InsetsF64(12, 0, 4, 0) }.IsVisible(() => row.Value.Name is not null))
        .Right(new TextBlock(() => VisibleText.Of(row.Value.Code ?? "")) { Kind = TextKind.Caption, Color = ThemeColor.InkFaint, MaxLines = 1, Trimming = TextTrimming.End, VerticalAlignment = VerticalAlignment.Center, Margin = new InsetsF64(12, 0, 0, 0) }.MaxWidth(() => 220 * _context.TextScale).IsVisible(() => row.Value.Code is not null))

        // The sign says it only to those who see it.
        .Center(new TextBlock(() => VisibleText.Of(row.Value.Text)) { MaxLines = 1, Trimming = TextTrimming.End, VerticalAlignment = VerticalAlignment.Center, Margin = new InsetsF64(9, 0, 0, 0) }.Name(() => VisibleText.Of($"{GetName(row.Value)}: {row.Value.Text}")));

    private static string GetName(Row row) => row.IsWarning ? "Warning" : "Error";

    /// <param name="Index">Its place in the list.</param>
    /// <param name="Text">What is wrong.</param>
    /// <param name="Code">Its number, or the name of the test, or <see langword="null"/>.</param>
    /// <param name="IsWarning">Whether it works all the same.</param>
    /// <param name="Name">The name of the file, or <see langword="null"/> when it is about none.</param>
    /// <param name="Line">The number of the line, from 1, or 0.</param>
    /// <param name="Column">The number of the character in it, from 1, or 0.</param>
    internal sealed record Row(int Index, string Text, string? Code, bool IsWarning, string? Name, int Line, int Column)
    {
        /// <summary>Gets the open text in which it was found while somebody writes, or <see langword="null"/>.</summary>
        public OpenText? Source { get; init; }

        /// <summary>Gets the file that a build or a test has named, or <see langword="null"/>.</summary>
        public string? Path { get; init; }
    }
}
