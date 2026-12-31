// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using Editor.Model;
using XenoAtom.Drawing;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace Editor.Views;

/// <summary>Shows a <see cref="Difference"/>: the lines of both texts with their numbers, and a ground behind those that are only in one of them.</summary>
internal sealed class DifferenceEditor : DocumentEditor
{
    // The ground goes on through the space between the numbers and the text. The numbers cut off what is too long.
    private const double Before = 20;

    private ImmutableArray<DifferenceLine> _lines = [];

    /// <summary>Initializes a new instance of the <see cref="DifferenceEditor"/> class.</summary>
    public DifferenceEditor() : base(new TextDocument())
    {
        IsReadOnly = true;
        AddMargin(new Numbers(this));
    }

    /// <inheritdoc/>
    protected override TextKind TextKind => TextKind.Code;

    /// <summary>Gets the line of the new text at the caret, from 1 on.</summary>
    public int NewLine => GetLine(Line).New;

    /// <summary>Shows other lines.</summary>
    /// <param name="difference">The lines.</param>
    public void Show(Difference difference)
    {
        _lines = difference.Lines;
        if (difference.Text != Document.CurrentSnapshot.ToString())
        {
            Document.Replace(0, Document.Length, difference.Text);
        }

        InvalidateLines();
    }

    /// <inheritdoc/>
    protected override void DrawBehindLine(DrawContext context, EditorLinePlace line) => DrawGround(context, line, line.Left - Before);

    private DifferenceLine GetLine(int number) => number <= _lines.Length ? _lines[number - 1] : default;

    private DifferenceKind DrawGround(DrawContext context, EditorLinePlace line, double left)
    {
        var kind = GetLine(line.Line).Kind;
        if (kind != DifferenceKind.Same)
        {
            context.Fill(RectF64.FromSize(left, line.Top, context.Bounds.Width - left, line.Height), kind switch { DifferenceKind.Added => ThemeColor.OkSoft, DifferenceKind.Removed => ThemeColor.FaultSoft, _ => ThemeColor.PlateLow });
        }

        return kind;
    }

    /// <summary>The numbers in the old and in the new text, and a sign, so that nobody needs the colors.</summary>
    private sealed class Numbers(DifferenceEditor editor) : EditorMargin(editor)
    {
        public new DifferenceEditor Editor => editor;

        // How many digits a number has, and the space at both sides of it.
        public int Digits => Math.Max(3, editor._lines is [.., var last] ? Math.Max(last.Old, last.New).ToString(CultureInfo.InvariantCulture).Length : 0);

        protected override double GetWidth(double characterWidth)
        {
            // The lines have changed with the text.
            _ = editor.Document.Version;
            return GetColumns(Digits) * characterWidth;
        }

        protected override ControlRenderer GetRenderer(Skin skin) => NumbersRenderer.Default;

        public static int GetColumns(int digits) => (2 * digits) + 6;
    }

    private sealed class NumbersRenderer : ControlRenderer<Numbers>
    {
        public static NumbersRenderer Default { get; } = new();

        public override SizeHints Measure(Numbers control, MeasureContext context) => default;

        public override void Render(Numbers control, DrawContext context)
        {
            var digits = control.Digits;
            var step = context.Bounds.Width / Numbers.GetColumns(digits);
            Span<char> text = stackalloc char[11];
            for (var i = 0; i < control.ShownLineCount; i++)
            {
                var place = control.GetShownLine(i);
                var line = control.Editor.GetLine(place.Line);
                var kind = control.Editor.DrawGround(context, place, 0);
                if (kind is DifferenceKind.Same or DifferenceKind.Removed)
                {
                    Write(line.Old, 1, text, context);
                }

                if (kind is DifferenceKind.Same or DifferenceKind.Added)
                {
                    Write(line.New, digits + 2, text, context);
                }

                if (kind is DifferenceKind.Added or DifferenceKind.Removed)
                {
                    context.Text(kind == DifferenceKind.Added ? "+" : "−", RectF64.FromSize(((2 * digits) + 3) * step, place.Top, 2 * step, place.RowHeight), TextKind.Code, kind == DifferenceKind.Added ? ThemeColor.OkInk : ThemeColor.FaultInk, TextAlign.Center);
                }

                void Write(int number, int column, Span<char> text, DrawContext context)
                {
                    _ = number.TryFormat(text, out var length, default, CultureInfo.InvariantCulture);
                    context.Text(text[..length], RectF64.FromSize((column - 1) * step, place.Top, (digits + 1) * step, place.RowHeight), TextKind.Code, ThemeColor.InkFaint, TextAlign.End);
                }
            }
        }
    }
}
