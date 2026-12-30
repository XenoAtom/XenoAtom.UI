// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Something that stands before the text of a <see cref="DocumentEditor"/>, such as the numbers of the lines. It goes up and down with the text, and stays when that goes to the side.</summary>
public abstract partial class EditorMargin : Control
{
    private protected EditorMargin(DocumentEditor editor)
    {
        Editor = editor;
        Cursor = CursorShape.Default;
    }

    /// <summary>Gets the editor.</summary>
    public DocumentEditor Editor { get; }

    /// <summary>Gets the width of now.</summary>
    [Bindable(IsCorrected = true)]
    internal partial double ShownWidth { get; private set; }

    /// <inheritdoc/>
    internal sealed override bool StartsPictures => true;

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <summary>Gets how wide it is. It runs again when something has changed that it has read.</summary>
    /// <param name="characterWidth">The width of a character of the text.</param>
    private protected abstract double GetWidth(double characterWidth);

    /// <summary>Finds out how wide it is now, on whole pixels.</summary>
    internal double UpdateWidth(double characterWidth, double scale)
    {
        var width = IsVisible ? Round(GetWidth(characterWidth), scale) : 0;
        ShownWidth = width;
        return width;
    }

    /// <summary>Gets the lines to draw, with their places in this margin. A run that calls this runs again when there are other ones.</summary>
    private protected ReadOnlySpan<Text.EditorLine> GetShownLines(out double top)
    {
        _ = Editor.LinesVersion;
        top = Editor.Surface.Bind.Places.Peek().Origin.Y;
        return Editor.Lines.Shown;
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
    }
}
