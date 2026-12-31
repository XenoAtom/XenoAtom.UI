// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>
/// Something that stands before the text of a <see cref="DocumentEditor"/>, such as the numbers of the lines. It scrolls up and down with the text, and stays when that goes to the side. Derive
/// from it for one of your own, and add it with <see cref="DocumentEditor.AddMargin"/>.
/// </summary>
/// <remarks>
/// <para>Its bounds are as high as the lines with glyphs, not as the view. Draw only what <see cref="GetShownLine"/> tells: these lines are in view or near to it.</para>
/// <para>A press on it selects lines, as beside the text of a word processor, except when the margin handles the press.</para>
/// <code>
/// sealed class LengthMargin(DocumentEditor editor) : EditorMargin(editor)
/// {
///     protected override double GetWidth(double characterWidth) => 6;
///
///     protected override ControlRenderer GetRenderer(Skin skin) => LengthMarginRenderer.Default;
/// }
/// </code>
/// </remarks>
public abstract partial class EditorMargin : Control
{
    /// <summary>Initializes a new instance of the <see cref="EditorMargin"/> class.</summary>
    /// <param name="editor">The editor before whose text it stands.</param>
    /// <exception cref="ArgumentNullException"><paramref name="editor"/> is <see langword="null"/>.</exception>
    protected EditorMargin(DocumentEditor editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        Editor = editor;
        Cursor = CursorShape.Default;
    }

    /// <summary>Gets the editor.</summary>
    public DocumentEditor Editor { get; }

    /// <summary>Gets how many lines have a place now. A run that calls this runs again when there are other ones.</summary>
    public int ShownLineCount
    {
        get
        {
            _ = Editor.LinesVersion;
            return Editor.Lines.Shown.Length;
        }
    }

    /// <summary>Gets the width of now.</summary>
    [Bindable(IsCorrected = true)]
    internal partial double ShownWidth { get; private set; }

    /// <inheritdoc/>
    internal sealed override bool StartsPictures => true;

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <summary>Gets a line and its place in this margin.</summary>
    /// <param name="index">The index among those that have a place, from the top. What is folded is not among them.</param>
    /// <returns>The line.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not less than <see cref="ShownLineCount"/>.</exception>
    public EditorLinePlace GetShownLine(int index)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)ShownLineCount, nameof(index));
        var line = Editor.Lines.Shown[index].Index;
        return new EditorLinePlace(line + 1, 0, Editor.Lines.GetTop(line) - Origin, Editor.Lines.RowHeight, Editor.Lines.GetHeight(line));
    }

    /// <summary>Finds the line at a point of the window, for an event of the pointer.</summary>
    /// <param name="point">The point, see <see cref="PointerEvent.PositionInWindow"/>.</param>
    /// <returns>The number of the line from 1, or <see langword="null"/> below the last one.</returns>
    public int? FindLineAt(PointF64 point)
    {
        var y = point.Y - GetPositionInWindow().Y + Origin;
        return Editor.Lines.Shown.IsEmpty || y < 0 || y >= Editor.Lines.Height ? null : Editor.Lines.FindLineAt(y) + 1;
    }

    /// <summary>Gets how wide it is. It runs again when something has changed that it has read.</summary>
    /// <param name="characterWidth">The width of a digit of the text.</param>
    /// <returns>The width.</returns>
    protected abstract double GetWidth(double characterWidth);

    /// <summary>Finds out how wide it is now, on whole pixels.</summary>
    internal double UpdateWidth(double characterWidth, double scale)
    {
        var width = IsVisible ? Round(GetWidth(characterWidth), scale) : 0;
        ShownWidth = width;
        return width;
    }

    /// <summary>Gets where this margin begins in the text.</summary>
    internal double Origin => Editor.Surface.Bind.Places.Peek().Origin.Y;

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
    }
}

/// <summary>
/// Says where a line of a <see cref="DocumentEditor"/> is drawn, so that a margin or an editor of an app can draw beside, behind or above it. <see cref="EditorMargin.GetShownLine"/> gives it, and
/// <see cref="DocumentEditor.DrawBehindLine"/> and <see cref="DocumentEditor.DrawOverLine"/> get it.
/// </summary>
/// <param name="Line">Its number. The first one is 1.</param>
/// <param name="Left">Where its text begins, in the visual that draws it. In a margin it is 0.</param>
/// <param name="Top">Its top in the visual that draws it.</param>
/// <param name="RowHeight">The height of a row. A line that is wrapped has several.</param>
/// <param name="Height">The height of the line, with all its rows and with what is below them.</param>
public readonly record struct EditorLinePlace(int Line, double Left, double Top, double RowHeight, double Height);
