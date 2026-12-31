// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

// Lines that somebody has hidden for a while.
public abstract partial class DocumentEditor
{
    // Only the setter of the finder makes it, so an app whose editors have none does not contain it.
    private FoldPart? _folds;

    // The mark behind a line that is folded, and the space before it, in characters.
    private const double FoldMarkGap = 1;
    private const double FoldMarkWidth = 3;

    /// <summary>
    /// Gets or sets what finds the parts of the text that can be folded, or <see langword="null"/>, which is the default. <see cref="IndentFoldFinder"/> is one for most languages. With one, a margin
    /// before the text has a mark for each part.
    /// </summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public ITextFoldFinder? FoldFinder
    {
        get
        {
            _ = FoldsVersion;
            return _folds?.Finder;
        }
        set
        {
            Sync();
            if (!ReferenceEquals(value, _folds?.Finder))
            {
                (_folds ??= new FoldPart(this)).SetFinder(value);
            }
        }
    }

    /// <summary>Gets a number that changes with what can be folded and what is.</summary>
    [Bindable(Kind = PropertyKind.Picture, IsCorrected = true)]
    internal partial int FoldsVersion { get; private set; }

    internal EditorFolds Folds => _folds!.Items;

    /// <summary>Gets whether it is known what can be folded in the text of now, for a test.</summary>
    internal bool HasFoundFolds => _folds?.Version == Document.Version;

    /// <summary>Gets whether another thread looks for them, for a test.</summary>
    internal bool IsFindingFolds => _folds is { IsFinding: true };

    /// <summary>Folds the smallest part around a line that is not folded yet. Its first line stays, with a mark at its end. A caret in the others goes there.</summary>
    /// <param name="line">The number of the line. The first one is 1.</param>
    /// <returns>Whether there was one. Right after the text has come, nobody knows the parts.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="line"/> is not a line of the text.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool Fold(int line)
    {
        BeginFold(line);
        return _folds?.CloseAround(line - 1) == true;
    }

    /// <summary>Shows the lines again that are folded at a line, or that hide it.</summary>
    /// <param name="line">The number of the line. The first one is 1.</param>
    /// <returns>Whether something was folded.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="line"/> is not a line of the text.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool Unfold(int line)
    {
        BeginFold(line);
        var place = TextNode.GetLine(Root, line - 1);
        return _folds?.Open(place.End, place.End) == true;
    }

    /// <summary>Folds all parts, also those inside others. There can be 5,000 at the same time.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void FoldAll()
    {
        BeginCommand();
        _folds?.CloseAll();
    }

    /// <summary>Shows all lines again.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void UnfoldAll()
    {
        BeginCommand();
        _folds?.Open(0, TextLength);
    }

    /// <summary>Gets whether lines are folded at the end of a line.</summary>
    internal bool IsFolded(int index) => index + 1 < Lines.Count && !Lines.IsHidden(index) && Lines.IsHidden(index + 1);

    /// <summary>Folds what begins at a line, or shows it again.</summary>
    /// <returns>Whether there is something.</returns>
    internal bool ToggleFold(int index)
    {
        BeginCommand();
        return _folds?.Toggle(index) == true;
    }

    /// <summary>Folds or opens at the main caret, and says it.</summary>
    private protected void FoldAtCaret(bool isOpening)
    {
        var line = Line;
        if (isOpening ? Unfold(line) : Fold(line))
        {
            var words = UIStrings.Of(this);
            SystemWindow?.Announce(isOpening ? words.LinesShown : words.LinesFolded);
        }
    }

    /// <summary>Gets the place of the mark behind a line that is folded, in the text.</summary>
    internal RectF64 GetFoldMark(EditorLine line)
    {
        var end = Lines.GetCaret(EditorLines.AtEnd(new DocumentLine(line.Index, line.Start, line.Length, 0)));
        return RectF64.FromSize(end.Left + (FoldMarkGap * Lines.CharacterWidth), end.Top, FoldMarkWidth * Lines.CharacterWidth, Lines.RowHeight);
    }

    /// <summary>Finds the line whose mark is at a point of the text.</summary>
    private EditorLine? FindFoldMark(PointF64 point)
    {
        var line = Lines.Find(Lines.FindLineAt(point.Y));
        return line is not null && IsFolded(line.Index) && GetFoldMark(line).Contains(point) ? line : null;
    }

    private void BeginFold(int line)
    {
        BeginCommand();
        ArgumentOutOfRangeException.ThrowIfLessThan(line, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(line, TextNode.GetLineCount(Root));
    }

    private void TellFolds()
    {
        FoldsVersion = Bind.FoldsVersion.Peek() + 1;
        Surface.Invalidate();
    }
}
