// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The margin of a <see cref="DocumentEditor"/> with a mark for each part that can be folded, see <see cref="DocumentEditor.FoldFinder"/>. A press on it folds the part or shows it again.</summary>
public sealed class EditorFolding : EditorMargin
{
    internal EditorFolding(DocumentEditor editor) : base(editor)
    {
    }

    /// <inheritdoc/>
    protected override double GetWidth(double characterWidth) => 2 * characterWidth;

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e is { Button: PointerButton.Left, Modifiers: KeyModifiers.None } && FindLineAt(e.PositionInWindow) is { } line)
        {
            e.IsHandled = Editor.ToggleFold(line - 1);
        }
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetEditorFolding(this);
    }

    /// <summary>For a renderer: gets the mark of a line.</summary>
    /// <param name="index">The index of the line, as in <see cref="EditorMargin.GetShownLine"/>.</param>
    /// <returns>Whether the lines below it are folded, or <see langword="null"/> when nothing can be folded there.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not less than <see cref="EditorMargin.ShownLineCount"/>.</exception>
    public bool? IsFolded(int index)
    {
        var line = GetShownLine(index).Line - 1;
        _ = Editor.FoldsVersion;
        return Editor.IsFolded(line) ? true : Editor.Folds.TryFind(line, out var fold) && fold.LastLineIndex > line ? false : null;
    }
}
