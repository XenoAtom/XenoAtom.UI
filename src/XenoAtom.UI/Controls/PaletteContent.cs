// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>What is on the plate of a <see cref="CommandPalette"/>: the field, the commands, and what the keys do. It keeps its height while there are fewer results, so that nothing jumps.</summary>
internal sealed partial class PaletteContent : Visual
{
    private const double Side = 8;

    // The ring of the field needs a part of it.
    private const double Gap = 4;

    private readonly double _width;
    private readonly SearchBox _field;
    private readonly PaletteList _list;
    private readonly VStack _hint;


    /// <summary>Initializes a new instance of the <see cref="PaletteContent"/> class.</summary>
    /// <param name="search">Finds the commands.</param>
    /// <param name="width">The width when there is room.</param>
    /// <param name="choose">Runs a command that somebody has chosen.</param>
    /// <param name="escape">Closes the palette.</param>
    public PaletteContent(PaletteSearch search, double width, Action<PaletteEntry> choose, Action escape)
    {
        _width = width;
        _field = new SearchBox { Delay = TimeSpan.Zero, MinHeight = 32 }.Name(() => UIStrings.Of(this).FindCommand).Placeholder(() => UIStrings.Of(this).FindCommand);
        _list = new PaletteList(search, () => _field.Text, choose, escape)
        {
            EmptyContent = () => new TextBlock { Color = ThemeColor.InkFaint }.Text(() => UIStrings.Of(this).NoCommandFound),
        };
        _field.Results = _list;
        _hint = new VStack(
            new Rule { Margin = new InsetsF64(1, 0) },
            new HStack(
                new KeyCap(new KeyGesture(Key.Up)),
                new KeyCap(new KeyGesture(Key.Down)),
                CreateNote(static strings => strings.ChooseHint),
                new KeyCap(new KeyGesture(Key.Enter)),
                CreateNote(static strings => strings.RunHint).Grow(1),
                new ResultCount(this))
            {
                Spacing = 6,
                Padding = new InsetsF64(12, 8),
            });
        AddChild(_field);
        AddChild(_list);
        AddChild(_hint);
    }

    /// <summary>Gets or sets the height of the list for the most results at the width that the palette has.</summary>
    [Bindable]
    private partial (double Width, int Count, double Height) Kept { get; set; }

    public void TakeKeyboard() => _field.Focus();

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var constraints = context.Constraints;
        var width = Math.Min(_width, constraints.MaxWidth);
        var side = context.Round(Side);
        var room = new LayoutConstraints(width, double.PositiveInfinity);
        var around = side + context.Round(Gap) + context.Measure(_field, new LayoutConstraints(width - (2 * side), double.PositiveInfinity)).Natural.Height + context.Measure(_hint, room).Natural.Height;
        var height = context.Measure(_list, room).Natural.Height;
        var kept = Kept;
        if (_list.ItemCount < kept.Count && context.Round(width) == kept.Width)
        {
            height = Math.Max(height, kept.Height);
        }

        return new SizeHints { Natural = new SizeF64(width, Math.Min(around + height, constraints.MaxHeight)), ShrinkX = 1, ShrinkY = 1 };
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var bounds = context.Bounds;
        var side = context.Round(Side);
        var width = context.Round(bounds.Width);
        var kept = Bind.Kept.Peek();
        if (_list.ItemCount >= kept.Count || width != kept.Width)
        {
            Kept = (width, _list.ItemCount, context.Measure(_list, new LayoutConstraints(bounds.Width, double.PositiveInfinity)).Natural.Height);
        }

        var field = context.Measure(_field, new LayoutConstraints(bounds.Width - (2 * side), double.PositiveInfinity)).Natural.Height;
        var hint = context.Measure(_hint, new LayoutConstraints(bounds.Width, double.PositiveInfinity)).Natural.Height;
        context.Arrange(_field, RectF64.FromSize(side, side, bounds.Width - (2 * side), field), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        var top = side + field + context.Round(Gap);
        context.Arrange(_list, RectF64.FromSize(0, top, bounds.Width, Math.Max(0, bounds.Height - hint - top)), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        context.Arrange(_hint, RectF64.FromSize(0, bounds.Height - hint, bounds.Width, hint), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    private static TextBlock CreateNote(Func<UIStrings, string> get)
    {
        var note = new TextBlock { Kind = TextKind.Caption, Color = ThemeColor.InkFaint };
        return note.Text(() => get(UIStrings.Of(note)));
    }

    /// <summary>The number of results. A screen reader says it when it changes.</summary>
    private sealed class ResultCount : Panel
    {
        public ResultCount(PaletteContent content) => Add(new TextBlock { Kind = TextKind.Caption, Color = ThemeColor.InkFaint }.Text(()
            => UIStrings.Of(this).GetResultCount(Write(content._list.ItemCount), Write(content._list.TotalCount))));

        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.States) = (Role.Status, SemanticStates.Live);

        private static string Write(int count) => count.ToString("N0", CultureInfo.CurrentCulture);
    }
}
