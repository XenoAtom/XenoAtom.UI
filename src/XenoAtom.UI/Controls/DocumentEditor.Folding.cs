// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.ExceptionServices;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

// Lines that somebody has hidden for a while.
public abstract partial class DocumentEditor
{
    // After a change, the editor waits until somebody has written nothing for so long. What was found goes with the text until then.
    private static readonly TimeSpan s_foldPause = TimeSpan.FromMilliseconds(250);

    // A text that is not longer is searched at once by a quick finder. It has some hundred lines.
    private const int QuickFoldLength = 32 * 1024;

    // The mark behind a line that is folded, and the space before it, in characters.
    private const double FoldMarkGap = 1;
    private const double FoldMarkWidth = 3;

    private readonly EditorFolds _folds = new();
    private ITextFoldFinder? _foldFinder;
    private EditorFolding? _folding;
    private FoldJob? _foldJob;
    private UITimer? _foldTimer;

    // For which text the parts were found, or -1.
    private int _foldVersion = -1;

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
            return _foldFinder;
        }
        set
        {
            Sync();
            if (ReferenceEquals(value, _foldFinder))
            {
                return;
            }

            _foldFinder = value;
            if (_folding is null)
            {
                AddMargin(_folding = new EditorFolding(this));
            }

            _folding.IsVisible = value is not null;
            _foldVersion = -1;
            _foldJob?.Cancel();
            _foldJob = null;
            _foldTimer?.Stop();
            if (value is null)
            {
                UnfoldAll();
                _folds.Clear();
            }

            TellFolds();
        }
    }

    /// <summary>Gets a number that changes with what can be folded and what is.</summary>
    [Bindable(Kind = PropertyKind.Picture, IsCorrected = true)]
    internal partial int FoldsVersion { get; private set; }

    internal EditorFolds Folds => _folds;

    /// <summary>Gets whether it is known what can be folded in the text of now, for a test.</summary>
    internal bool HasFoundFolds => _foldVersion == Document.Version;

    /// <summary>Gets whether another thread looks for them, for a test.</summary>
    internal bool IsFindingFolds => _foldJob is not null;

    /// <summary>Folds the smallest part around a line that is not folded yet. Its first line stays, with a mark at its end. A caret in the others goes there.</summary>
    /// <param name="line">The number of the line. The first one is 1.</param>
    /// <returns>Whether there was one. Right after the text has come, nobody knows the parts.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="line"/> is not a line of the text.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool Fold(int line)
    {
        BeginFold(line);
        return _folds.TryFindAround(line - 1, Root, out var fold) && Close([fold]);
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
        return Open(place.End, place.End);
    }

    /// <summary>Folds all parts, also those inside others. There can be 5,000 at the same time.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void FoldAll()
    {
        BeginCommand();
        Close(_folds.Found);
    }

    /// <summary>Shows all lines again.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void UnfoldAll()
    {
        BeginCommand();
        Open(0, TextLength);
    }

    /// <summary>Gets whether lines are folded at the end of a line.</summary>
    internal bool IsFolded(int index) => index + 1 < Lines.Count && !Lines.IsHidden(index) && Lines.IsHidden(index + 1);

    /// <summary>Folds what begins at a line, or shows it again.</summary>
    /// <returns>Whether there is something.</returns>
    internal bool ToggleFold(int index)
    {
        BeginCommand();
        var end = TextNode.GetLine(Root, index).End;
        return _folds.IsClosed(end) ? Open(end, end) : _folds.TryFind(index, out var fold) && Close([fold]);
    }

    /// <summary>Folds or opens at the main caret, and says it.</summary>
    private protected void FoldAtCaret(bool isOpening)
    {
        var line = Line;
        if (isOpening ? Unfold(line) : Fold(line))
        {
            var words = UIStrings.Of(this);
            Window?.Announce(isOpening ? words.LinesShown : words.LinesFolded);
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

    private bool Close(ReadOnlySpan<TextFold> folds)
    {
        var hasClosed = false;
        foreach (var fold in folds)
        {
            if (fold.LastLine > fold.FirstLine)
            {
                hasClosed |= _folds.Close(new ClosedFold(TextNode.GetLine(Root, fold.FirstLine).End, TextNode.GetLine(Root, fold.LastLine).End));
            }
        }

        if (!hasClosed)
        {
            return false;
        }

        KeepPlace();
        HideLines();
        LeaveFolds();
        TellFolds();
        return true;
    }

    /// <summary>Opens each part that begins in a range of the text, or hides something of it.</summary>
    private bool Open(int start, int end)
    {
        var hasOpened = false;
        for (var i = _folds.Closed.Length - 1; i >= 0; i--)
        {
            var fold = _folds.Closed[i];
            if (fold.Start <= end && fold.End >= start)
            {
                if (!hasOpened)
                {
                    KeepPlace();
                    hasOpened = true;
                }

                _folds.Open(i);
                ShowHidden(new TextRange(fold.Start, fold.End));
            }
        }

        if (hasOpened)
        {
            // Those inside it are still folded.
            HideLines();
            TellFolds();
        }

        return hasOpened;
    }

    /// <summary>Hides the lines of all parts that are folded, as far as they are not hidden yet.</summary>
    private void HideLines()
    {
        if (!HasLook)
        {
            return;
        }

        var (first, last) = (0, -1);
        foreach (var fold in _folds.Closed)
        {
            var (start, end) = (Lines.GetLineIndex(fold.Start) + 1, Lines.GetLineIndex(fold.End));
            if (start > last + 1)
            {
                Hide(first, last);
                (first, last) = (start, end);
            }

            last = Math.Max(last, end);
        }

        Hide(first, last);
        if (_kept is var (anchor, place) && Lines.IsHidden(anchor.Line) && Lines.TryGetPrevious(anchor.Line, out var shown))
        {
            _kept = (new EditorAnchor(shown, 0, 0), place);
        }

        void Hide(int first, int last)
        {
            if (last >= first && Lines.GetTop(last + 1) > Lines.GetTop(first))
            {
                Lines.SetHidden(first, last + 1 - first, isHidden: true);
            }
        }
    }

    /// <summary>Shows the lines of a part that is not folded any more.</summary>
    private void ShowHidden(TextRange range)
    {
        var (first, last) = (Lines.GetLineIndex(range.Start) + 1, Lines.GetLineIndex(range.End));
        if (HasLook && last >= first)
        {
            Lines.SetHidden(first, last + 1 - first, isHidden: false);
        }
    }

    /// <summary>Puts the carets that are in what was just folded at the end of the line above it.</summary>
    private void LeaveFolds()
    {
        using var buffer = new PooledBuffer<EditorSelection>(CaretList.Count);
        var hasMoved = false;
        for (var i = 0; i < buffer.Length; i++)
        {
            var item = CaretList.Items[i];
            var (anchor, caret) = (Leave(item.Anchor), Leave(item.Caret.Index));
            hasMoved |= anchor != item.Anchor || caret != item.Caret.Index;
            buffer.Span[i] = anchor == item.Anchor && caret == item.Caret.Index ? item : new EditorSelection(caret);
        }

        if (hasMoved)
        {
            SetCarets(buffer.Span, CaretList.MainIndex, reveals: false);
        }

        int Leave(int position)
        {
            // From the last one to the first one: the line above one can be hidden by another one before it.
            var folds = _folds.Closed;
            for (var i = folds.Length - 1; i >= 0; i--)
            {
                position = position > folds[i].Start && position <= folds[i].End ? folds[i].Start : position;
            }

            return position;
        }
    }

    /// <summary>Opens what is folded around a caret, so that somebody sees where the caret is. A selection can go over it.</summary>
    private void OpenFoldsAtCarets()
    {
        var hasOpened = false;
        for (var i = _folds.Closed.Length - 1; i >= 0; i--)
        {
            var fold = _folds.Closed[i];
            var items = CaretList.Items;
            for (var at = FindCaret(fold.Start); at < items.Length && items[at].Start <= fold.End; at++)
            {
                if (IsInside(items[at].Anchor, fold) || IsInside(items[at].Caret.Index, fold))
                {
                    if (!hasOpened)
                    {
                        KeepPlace();
                        hasOpened = true;
                    }

                    _folds.Open(i);
                    ShowHidden(new TextRange(fold.Start, fold.End));
                    break;
                }
            }
        }

        if (hasOpened)
        {
            HideLines();
            TellFolds();
        }

        static bool IsInside(int position, ClosedFold fold) => position > fold.Start && position <= fold.End;
    }

    /// <summary>Goes with the changes of the text.</summary>
    private void MoveFolds(ReadOnlySpan<TextChange> changes)
    {
        if (_folds.Found.IsEmpty && _folds.Closed.IsEmpty)
        {
            return;
        }

        var opened = _folds.Apply(changes, Root, out var isTouched);
        foreach (var range in opened)
        {
            ShowHidden(range);
        }

        if (!opened.IsEmpty || isTouched)
        {
            HideLines();
        }

        TellFolds();
    }

    private void ForgetFolds()
    {
        EndFolds();
        _foldVersion = -1;
        if (!_folds.Found.IsEmpty || !_folds.Closed.IsEmpty)
        {
            _folds.Clear();
            TellFolds();
        }
    }

    private void TellFolds()
    {
        FoldsVersion = Bind.FoldsVersion.Peek() + 1;
        Surface.Invalidate();
    }

    // ---- Finding

    /// <summary>Finds what can be folded, when the text has changed since the last time. For a long text, another thread does.</summary>
    private void UpdateFolds(Application application)
    {
        if (_foldFinder is null || _foldJob is not null || _foldVersion == _version || _foldTimer is { IsRunning: true })
        {
            return;
        }

        if (_foldVersion < 0)
        {
            FindFolds(application);
            return;
        }

        // Each letter begins the pause again.
        _foldTimer ??= new UITimer(s_foldPause, FindFolds);
        _foldTimer.Start();
    }

    private void FindFolds()
    {
        if (Window?.Application is { } application)
        {
            Sync();
            FindFolds(application);
        }
    }

    private void FindFolds(Application application)
    {
        if (_foldJob is not null || _foldFinder is not { } finder)
        {
            return;
        }

        var snapshot = _shownDocument!.CurrentSnapshot;
        if (!finder.IsQuick || snapshot.Length > QuickFoldLength)
        {
            _foldJob = new FoldJob(this, application, finder, snapshot);
            _ = Task.Run(_foldJob.Run);
            return;
        }

        var folds = new List<TextFold>();
        try
        {
            finder.FindFolds(snapshot, folds, CancellationToken.None);
        }
        catch (Exception exception)
        {
            // This can be in the middle of a frame.
            _foldVersion = snapshot.Version;
            application.Dispatcher.Post(static state => state.Editor.FailFolds(state.Finder, state.Exception), (Editor: this, Finder: finder, Exception: exception));
            return;
        }

        TakeFolds(folds, snapshot);
    }

    /// <summary>The app hears of an error in a finder as of any other one, and the finder is not asked again.</summary>
    private void FailFolds(ITextFoldFinder finder, Exception exception)
    {
        if (ReferenceEquals(_foldFinder, finder))
        {
            FoldFinder = null;
        }

        ExceptionDispatchInfo.Throw(exception);
    }

    private void EndFolds()
    {
        _foldJob?.Cancel();
        _foldJob = null;
        _foldTimer?.Stop();
        _foldTimer = null;
    }

    private sealed class FoldJob(DocumentEditor owner, Application application, ITextFoldFinder finder, TextSnapshot snapshot)
    {
        private readonly CancellationTokenSource _source = new();
        private readonly List<TextFold> _folds = [];
        private Exception? _error;

        public void Cancel() => _source.Cancel();

        public void Run()
        {
            try
            {
                finder.FindFolds(snapshot, _folds, _source.Token);
            }
            catch (OperationCanceledException) when (_source.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                _error = exception;
            }

            try
            {
                application.Dispatcher.Post(static job => job.End(), this);
            }
            catch (InvalidOperationException)
            {
                // The application has ended.
            }
        }

        private void End()
        {
            // It forgets the work for another document.
            owner.Sync();
            if (!ReferenceEquals(owner._foldJob, this))
            {
                return;
            }

            owner._foldJob = null;
            if (_error is not null)
            {
                owner.FailFolds(finder, _error);
            }

            owner.TakeFolds(_folds, snapshot);
        }
    }

    private void TakeFolds(List<TextFold> folds, TextSnapshot snapshot)
    {
        if (!_shownDocument!.TryGetChanges(snapshot, out var changes))
        {
            // It is another text now.
            _foldVersion = -1;
            Surface.Invalidate();
            return;
        }

        _foldVersion = snapshot.Version;
        var opened = _folds.Set(folds, changes, Root, out var isOther);
        if (!isOther)
        {
            // Most changes of a text leave its parts as they are.
            if (_foldVersion != _version)
            {
                // Somebody has written meanwhile, so it looks again after a pause.
                Surface.Invalidate();
            }

            return;
        }

        KeepPlace();
        foreach (var range in opened)
        {
            ShowHidden(range);
        }

        HideLines();
        LeaveFolds();
        TellFolds();
    }
}
