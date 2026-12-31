// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Selects in random contents, and compares what is copied with a simple model.</summary>
[TestClass]
public sealed class TextSelectionAgreementTests
{
    /// <summary>From any place to any other one, in both directions of the drag and of the text.</summary>
    [TestMethod]
    [DataRow(FlowDirection.LeftToRight)]
    [DataRow(FlowDirection.RightToLeft)]
    public void ADrag_SelectsWhatTheModelSays(FlowDirection direction)
    {
        for (var seed = 0; seed < 40; seed++)
        {
            var random = new Random(seed);
            var model = new Model(random);
            var area = new TextSelectionArea(new HStack(model.Create(3)) { Padding = new InsetsF64(50) });
            using var app = new TestApplication(() => new Window("Test") { Width = 3000, Height = 3000, FlowDirection = direction, Content = new HStack(area) });
            app.Activate();
            var texts = model.Read();
            var places = texts.Where(static text => GetText(text.Visual).Length > 0).Select(static text => text.Visual).ToArray();
            for (var round = 0; round < 8 && places.Length > 0; round++)
            {
                var (from, to) = (GetPlace(places[random.Next(places.Length)]), GetPlace(places[random.Next(places.Length)]));
                app.Advance(TimeSpan.FromSeconds(2));
                TextFieldKeyTests.Press(app, from.Point);

                // Far away first, so that it is a drag and no click.
                Move(app, new PointF64(from.Point.X + 40, from.Point.Y + 40));
                Move(app, to.Point);
                var expected = GetCopy(texts, from.Text, from.Index, to.Text, to.Index);
                Assert.AreEqual(expected, area.GetSelectedText(), $"seed {seed}, round {round}: {from} to {to}");
                TextFieldKeyTests.Release(app, to.Point);
                app.PressKey(Key.C, KeyModifiers.Control);
                Assert.AreEqual(expected.Length == 0 ? app.System.Clipboard.Text : expected, app.System.Clipboard.Text);
            }

            app.PressKey(Key.A, KeyModifiers.Control);
            if (places.Length > 0)
            {
                Assert.AreEqual(GetCopy(texts, texts[0].Visual, 0, texts[^1].Visual, int.MaxValue), area.GetSelectedText(), $"seed {seed}: all");
            }

            Assert.IsEmpty(app.System.Launcher.Links);

            (Visual Text, int Index, PointF64 Point) GetPlace(Visual text)
            {
                var (shown, lines) = ((ISelectableText)text, ((ISelectableText)text).Shown!);
                var index = random.Next(lines.Text.Length + 1);
                var (caret, origin) = (lines.GetCaret(index), text.GetPositionInWindow());
                return (text, index, new PointF64(origin.X + shown.GetLeft(lines) + caret.Left, origin.Y + caret.Center.Y));
            }
        }
    }

    /// <summary>Texts change, come, go and move while something is selected, several of them in one frame.</summary>
    [TestMethod]
    public void Changes_KeepTheEnds()
    {
        for (var seed = 0; seed < 60; seed++)
        {
            var random = new Random(seed);
            var number = 0;
            var (stack, grid) = (new VStack(), new Grid { ColumnSpacing = 10 }.Columns(Track.Auto, Track.Auto));
            stack.Add(grid);
            for (var i = 0; i < 6; i++)
            {
                stack.Insert(random.Next(stack.Children.Length + 1), CreateText());
                grid.Cell(i / 2, i % 2, CreateText());
            }

            var area = new TextSelectionArea(stack);
            using var app = new TestApplication(() => new Window("Test") { Width = 600, Height = 600, Content = area });
            app.Activate();
            var all = Read();
            var (anchor, active) = (all[random.Next(all.Count)].Visual, all[random.Next(all.Count)].Visual);
            var (anchorIndex, activeIndex) = (random.Next(GetText(anchor).Length + 1), random.Next(GetText(active).Length + 1));
            TextFieldKeyTests.Press(app, GetPoint(anchor, anchorIndex));
            Move(app, new PointF64(590, 590));
            Move(app, GetPoint(active, activeIndex));
            TextFieldKeyTests.Release(app, GetPoint(active, activeIndex));
            var isThere = true;
            var history = $"start {Print()}";
            for (var round = 0; round < 25; round++)
            {
                app.Run(() =>
                {
                    for (var i = random.Next(3); i >= 0; i--)
                    {
                        Change();
                    }
                });

                all = Read();
                history += $"\n   {round}: {Print()} -> {area.GetSelectedText()}";
                isThere &= all.Any(text => text.Visual == anchor) && all.Any(text => text.Visual == active);
                var expected = isThere ? GetCopy(all, anchor, anchorIndex, active, activeIndex) : "";
                Assert.AreEqual(expected, area.GetSelectedText(), $"seed {seed}, round {round}: {GetText(anchor)}|{anchorIndex} to {GetText(active)}|{activeIndex} in {string.Join(", ", all.Select(static text => (text.IsInRow ? "+" : "") + GetText(text.Visual)))} {history}");
                foreach (var (text, _, _) in all)
                {
                    var range = ((ISelectableText)text).Selection?.Range ?? default;
                    Assert.IsTrue(range.Length == 0 || expected.Contains(GetText(text)[range.Start..range.End]), $"seed {seed}, round {round}: {GetText(text)}");
                }

                // What is drawn is what is copied, also after everything between the ends was hidden for a while.
                Assert.AreEqual(expected.Length > 0, all.Any(static text => ((ISelectableText)text.Visual).Selection is { Range.Length: > 0 }), $"seed {seed}, round {round}: {history}");
            }

            string Print() => $"{GetText(anchor)}|{anchorIndex} to {GetText(active)}|{activeIndex} in {string.Join(", ", Read().Select(static text => (text.IsInRow ? "+" : "") + GetText(text.Visual)))}";

            void Change()
            {
                var index = random.Next(stack.Children.Length);
                switch (random.Next(7))
                {
                    case 0:
                        stack.Insert(index, CreateText());
                        break;
                    case 1 when stack.Children[index] is TextBlock && random.Next(3) == 0:
                        stack.Remove(stack.Children[index]);
                        break;
                    case 2:
                        var moved = stack.Children[index];
                        stack.Remove(moved);
                        stack.Insert(random.Next(stack.Children.Length + 1), moved);
                        break;
                    case 3:
                        grid.Cell(random.Next(3), random.Next(2), grid.Children[random.Next(grid.Children.Length)]);
                        break;
                    case 4:
                        // An empty text is a cell or a line without letters.
                        ((TextBlock)Read()[random.Next(Read().Count)].Visual).Text = "";
                        break;
                    default:
                        var texts = Read();
                        ((TextBlock)texts[random.Next(texts.Count)].Visual).Text = CreateWords();
                        break;
                }
            }

            List<(Visual Visual, bool IsInRow, int Tabs)> Read()
            {
                var texts = new List<(Visual, bool, int)>();
                foreach (var child in stack.Children)
                {
                    if (child is TextBlock)
                    {
                        texts.Add((child, false, 0));
                        continue;
                    }

                    var columns = GetColumns(grid.Children.ToArray().Select(child => grid.GetCell(child).Column));
                    foreach (var row in grid.Children.ToArray().GroupBy(grid.GetCell).GroupBy(static cell => cell.Key.Row).OrderBy(static row => row.Key))
                    {
                        AddRow(texts, [.. row.OrderBy(static cell => cell.Key.Column).SelectMany(cell => cell.Select(text => (text, columns.IndexOf(cell.Key.Column))))]);
                    }
                }

                return texts;
            }

            TextBlock CreateText() => new(CreateWords());

            string CreateWords() => $"{number++} " + new string('x', random.Next(1, 9));
        }
    }

    /// <summary>The rule for a copy, in the simplest words: rows, and in them the parts of the texts.</summary>
    private static string GetCopy(List<(Visual Visual, bool IsInRow, int Tabs)> texts, Visual from, int fromIndex, Visual to, int toIndex)
    {
        var (first, last) = (texts.FindIndex(text => text.Visual == from), texts.FindIndex(text => text.Visual == to));
        if (first > last || (first == last && fromIndex > toIndex))
        {
            (first, fromIndex, last, toIndex) = (last, toIndex, first, fromIndex);
        }

        var rows = new List<List<string>>();
        for (var i = first; i <= last; i++)
        {
            var text = GetText(texts[i].Visual);
            var (start, end) = (i == first ? Math.Min(fromIndex, text.Length) : 0, i == last ? Math.Min(toIndex, text.Length) : text.Length);
            if (i == first && first < last && text.Length > 0 && start == text.Length)
            {
                continue;
            }

            if (rows.Count == 0 || !texts[i].IsInRow)
            {
                rows.Add([]);
            }

            for (var tabs = i == first || (rows.Count == 1 && rows[0].Count == 0 && texts[i].IsInRow) ? 0 : texts[i].Tabs - (texts[i].IsInRow ? 1 : 0); tabs > 0; tabs--)
            {
                rows[^1].Add("");
            }

            rows[^1].Add(text[start..end]);
        }

        return string.Join('\n', rows.Select(static row => string.Join('\t', row).TrimEnd('\t')).Where(static row => row.Length > 0));
    }

    /// <summary>The columns in which something stands. All others are none for a copy.</summary>
    private static List<int> GetColumns(IEnumerable<int> columns) => [.. columns.Distinct().Order()];

    private static void AddRow(List<(Visual, bool, int)> texts, ReadOnlySpan<(Visual Text, int Column)> row)
    {
        for (var i = 0; i < row.Length; i++)
        {
            texts.Add((row[i].Text, i > 0, i > 0 ? Math.Max(1, row[i].Column - row[i - 1].Column) : row[i].Column));
        }
    }

    private static string GetText(Visual text) => text is TextBlock block ? block.Text! : string.Concat(((Paragraph)text).Runs!.Select(static run => run.Text));

    private static PointF64 GetPoint(Visual text, int index)
    {
        var (shown, origin) = ((ISelectableText)text, text.GetPositionInWindow());
        var caret = shown.Shown!.GetCaret(index);
        return new PointF64(origin.X + shown.GetLeft(shown.Shown) + caret.Left, origin.Y + caret.Center.Y);
    }

    private static void Move(TestApplication app, PointF64 place)
        => app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = place, HeldButtons = PointerButtons.Left });

    /// <summary>Makes stacks and grids in each other. It knows the texts in their order, because it has put them there.</summary>
    private sealed class Model(Random random)
    {
        private readonly List<(Visual Text, bool IsInRow, int Tabs)> _texts = [];
        private int _number;

        public List<(Visual Visual, bool IsInRow, int Tabs)> Read() => [.. _texts];

        public Visual Create(int depth)
        {
            switch (depth == 0 ? 0 : random.Next(6))
            {
                case 0 or 1:
                    var text = CreateText();
                    _texts.Add((text, false, 0));
                    return text;
                case 2 or 3:
                    return new VStack([.. CreateMany(depth)]) { Spacing = random.Next(3) * 8 };
                case 4:
                    return new HStack([.. CreateMany(depth)]) { Spacing = 10 };
                default:
                    return CreateGrid(depth);
            }
        }

        private List<Visual> CreateMany(int depth)
        {
            var parts = new List<Visual>();
            for (var i = random.Next(1, 4); i >= 0; i--)
            {
                parts.Add(random.Next(6) switch
                {
                    0 => new Button("Button"),
                    1 => new Plate(Create(depth - 1)),
                    _ => Create(depth - 1),
                });
            }

            return parts;
        }

        /// <summary>The cells are read row by row, and added in another order.</summary>
        private Grid CreateGrid(int depth)
        {
            var grid = new Grid { ColumnSpacing = 12, RowSpacing = 4 }.Columns(Track.Auto, Track.Auto, Track.Auto);
            var cells = new List<(int Row, int Column, Visual Content)>();
            var firsts = new List<(int Row, int Column, int Text)>();
            for (var row = 0; row < 3; row++)
            {
                for (var column = 0; column < 3; column++)
                {
                    if (random.Next(5) == 0)
                    {
                        continue;
                    }

                    var first = _texts.Count;
                    cells.Add((row, column, random.Next(3) == 0 ? Create(depth - 1) : Create(0)));
                    if (_texts.Count > first)
                    {
                        firsts.Add((row, column, first));
                    }
                }
            }

            var columns = GetColumns(firsts.Select(static cell => cell.Column));
            for (var i = 0; i < firsts.Count; i++)
            {
                var (row, column, text) = firsts[i];
                var isInRow = i > 0 && firsts[i - 1].Row == row;
                _texts[text] = (_texts[text].Text, isInRow, _texts[text].Tabs + columns.IndexOf(column) - (isInRow ? columns.IndexOf(firsts[i - 1].Column) : 0));
            }

            foreach (var (row, column, content) in cells.OrderBy(_ => random.Next()).ToArray())
            {
                grid.Cell(row, column, content);
            }

            return grid;
        }

        private Visual CreateText()
        {
            var words = random.Next(7) == 0 ? "" : $"Text {_number++}";
            return random.Next(3) switch
            {
                0 => new Paragraph(words, new ParagraphRun(words.Length == 0 ? "" : " a link") { Link = new Uri("https://example.com/") }),
                1 => new Paragraph(new ParagraphRun(words) { IsStrong = true }),
                _ => new TextBlock(words),
            };
        }
    }
}
