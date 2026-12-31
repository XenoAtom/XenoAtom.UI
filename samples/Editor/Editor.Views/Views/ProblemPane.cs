// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Files.Views;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Editor.Views;

/// <summary>The problems of the open texts, one line for each. The status bar opens it.</summary>
internal sealed class ProblemPane : IDisposable
{
    private const double RowHeight = 28;
    private const double MostRows = 6.5;

    private readonly EditorContext _context;
    private readonly BindableList<Row> _rows = [];
    private readonly Run _follower;

    /// <summary>Initializes a new instance of the <see cref="ProblemPane"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="open">Goes to a problem, and says whether the keyboard goes there too.</param>
    /// <param name="close">Takes the pane away.</param>
    public ProblemPane(EditorContext context, Action<FoundProblem, bool> open, Command close)
    {
        _context = context;
        List = new ListView<Row, int>(_rows, static row => row.Index, CreateRow)
        {
            Name = "Problems",
            ItemText = static row => VisibleText.Of($"{GetName(row)}, {row.Found.Problem.Text}, {row.Found.Text.Name}, line {row.Found.Line}"),
            SelectionMode = SelectionMode.One,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            EmptyContent = static () => new TextBlock("Nothing is wrong in the open files") { Color = ThemeColor.InkSoft, Margin = new InsetsF64(12, 4) },
        }.RowHeight(() => RowHeight * context.TextScale).MaxHeight(() => RowHeight * context.TextScale * MostRows);
        List.OnSelectionChanged(_ =>
        {
            if (List.TryGetCurrent(out var row) && List.Selection.Contains(row.Index))
            {
                open(row.Found, false);
            }
        });
        List.OnActivated(e => open(e.Value.Found, true));
        var head = new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new InsetsF64(12, 4, 6, 2) }
            .Right(Button.IconOnly(close).Kind(ButtonKind.Quiet))
            .Center(new TextBlock("Problems") { Kind = TextKind.Subheading, VerticalAlignment = VerticalAlignment.Center });
        Visual = new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch }.Top(head).Center(List);
        _follower = new Follower<FoundProblem[]>(() => [.. context.Session.Texts.SelectMany(static text => text.Problems.Items)], Show).Start();
    }

    /// <summary>Gets the visual.</summary>
    public Visual Visual { get; }

    /// <summary>Gets the list.</summary>
    public ListView<Row, int> List { get; }

    /// <inheritdoc/>
    public void Dispose() => _follower.Dispose();

    // While somebody writes, most lines stay the same, and the list with them.
    private void Show(FoundProblem[] found)
    {
        for (var i = 0; i < found.Length; i++)
        {
            var row = new Row(i, found[i]);
            if (i == _rows.Count)
            {
                _rows.Add(row);
            }
            else if (_rows[i] != row)
            {
                _rows[i] = row;
            }
        }

        while (_rows.Count > found.Length)
        {
            _rows.RemoveAt(_rows.Count - 1);
        }
    }

    private EdgeLayout CreateRow(State<Row> row) => new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
        .Left(new Icon(Icons.Error).Data(() => row.Value.Found.Problem.IsWarning ? Icons.Warning : Icons.Error).Color(() => row.Value.Found.Problem.IsWarning ? ThemeColor.Caution : ThemeColor.Fault).VerticalAlignment(VerticalAlignment.Center))
        .Right(new HStack(
            Drawing.ForKind(_context, () => row.Value.Found.Text.Kind).VerticalAlignment(VerticalAlignment.Center),
            new TextBlock(() => VisibleText.Of($"{row.Value.Found.Text.Name}:{row.Value.Found.Line}")) { Color = ThemeColor.InkSoft, VerticalAlignment = VerticalAlignment.Center }) { Spacing = 7, Margin = new InsetsF64(12, 0, 4, 0) })

        // The sign says it only to those who see it.
        .Center(new TextBlock(() => VisibleText.Of(row.Value.Found.Problem.Text)) { MaxLines = 1, Trimming = TextTrimming.End, VerticalAlignment = VerticalAlignment.Center, Margin = new InsetsF64(9, 0, 0, 0) }.Name(() => VisibleText.Of($"{GetName(row.Value)}: {row.Value.Found.Problem.Text}")));

    private static string GetName(Row row) => row.Found.Problem.IsWarning ? "Warning" : "Error";

    /// <param name="Index">Its place in the list.</param>
    /// <param name="Found">The problem.</param>
    internal sealed record Row(int Index, FoundProblem Found);
}
