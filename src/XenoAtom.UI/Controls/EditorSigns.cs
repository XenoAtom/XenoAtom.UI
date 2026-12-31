// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The margin of a <see cref="DocumentEditor"/> with a sign for what an app says about a line, see <see cref="DocumentEditor.SetNotes(string, ReadOnlySpan{EditorNote})"/>.</summary>
public sealed class EditorSigns : EditorMargin
{
    // The bar at the side, and the sign with the space around it.
    private const double RowsWide = 1.15;

    internal EditorSigns(DocumentEditor editor) : base(editor)
    {
    }

    /// <inheritdoc/>
    protected override double GetWidth(double characterWidth) => Editor.Lines.NextRowHeight * RowsWide;

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e is { Button: PointerButton.Left, Modifiers: KeyModifiers.None } && FindLineAt(e.PositionInWindow) is { } line)
        {
            e.IsHandled = Editor.PressSign(line);
        }
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetEditorSigns(this);
    }

    /// <summary>For a renderer: gets the signs of all lines that have a place.</summary>
    /// <param name="signs">Gets one item for each line, <see cref="EditorMargin.ShownLineCount"/> of them.</param>
    /// <exception cref="ArgumentException"><paramref name="signs"/> is too short.</exception>
    public void GetSigns(Span<EditorLineSigns> signs)
    {
        var count = ShownLineCount;
        if (signs.Length < count)
        {
            throw new ArgumentException("There is not enough space for all lines.", nameof(signs));
        }

        signs = signs[..count];
        for (var i = 0; i < count; i++)
        {
            signs[i] = new EditorLineSigns(GetShownLine(i), Sign: null, Change: null, IsAfterRemoved: false);
        }

        // The notes come in the order of the text, but one of many lines ends after others that begin later.
        var first = 0;
        var lines = Editor.Lines.Shown;
        foreach (var note in Editor.Notes)
        {
            while (first < count && note.Start > lines[first].Start + lines[first].Length)
            {
                first++;
            }

            if (first == count)
            {
                break;
            }

            switch (note.Note.Kind)
            {
                case EditorNoteKind.Removed:
                    if (note.Start >= lines[first].Start)
                    {
                        signs[first] = signs[first] with { IsAfterRemoved = true };
                    }

                    break;
                case EditorNoteKind.Added or EditorNoteKind.Changed:
                    for (var i = first; i < count && (note.End > lines[i].Start || note.Start >= lines[i].Start); i++)
                    {
                        signs[i] = signs[i] with { Change = note.Note.Kind };
                    }

                    break;
                default:
                    if (note.Start >= lines[first].Start && (signs[first].Sign is not { } other || EditorNote.GetRank(other) < note.Note.Rank))
                    {
                        signs[first] = signs[first] with { Sign = note.Note.Kind };
                    }

                    break;
            }
        }
    }
}

/// <summary>Tells a renderer of <see cref="EditorSigns"/> what to draw beside a line. The margin has made it from all notes of the line, see <see cref="EditorSigns.GetSigns"/>.</summary>
/// <param name="Place">The place of the line.</param>
/// <param name="Sign">The most important sign of the line, or <see langword="null"/>.</param>
/// <param name="Change"><see cref="EditorNoteKind.Added"/> or <see cref="EditorNoteKind.Changed"/> when the line is not as it was, or <see langword="null"/>.</param>
/// <param name="IsAfterRemoved">Whether lines before this one have gone.</param>
public readonly record struct EditorLineSigns(EditorLinePlace Place, EditorNoteKind? Sign, EditorNoteKind? Change, bool IsAfterRemoved);
