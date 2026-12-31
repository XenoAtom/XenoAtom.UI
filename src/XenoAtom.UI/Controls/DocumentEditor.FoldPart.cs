// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.ExceptionServices;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

public abstract partial class DocumentEditor
{
    /// <summary>Folds the lines of an editor, and finds what can be folded.</summary>
    private sealed class FoldPart(DocumentEditor editor)
    {
        // After a change, the editor waits until somebody has written nothing for so long. What was found goes with the text until then.
        private static readonly TimeSpan s_pause = TimeSpan.FromMilliseconds(250);

        // A text that is not longer is searched at once by a quick finder. It has some hundred lines.
        private const int QuickLength = 32 * 1024;

        private EditorFolding? _margin;
        private FoldJob? _job;
        private UITimer? _timer;

        /// <summary>Gets what can be folded, and what is.</summary>
        public EditorFolds Items { get; } = new();

        public ITextFoldFinder? Finder { get; private set; }

        /// <summary>Gets for which text the parts were found, or -1.</summary>
        public int Version { get; private set; } = -1;

        /// <summary>Gets whether another thread looks for them.</summary>
        public bool IsFinding => _job is not null;

        public void SetFinder(ITextFoldFinder? finder)
        {
            Finder = finder;
            if (_margin is null)
            {
                editor.AddMargin(_margin = new EditorFolding(editor));
            }

            _margin.IsVisible = finder is not null;
            End();
            Version = -1;
            if (finder is null)
            {
                editor.UnfoldAll();
                Items.Clear();
            }

            editor.TellFolds();
        }

        /// <summary>Takes over what another editor with the same text has.</summary>
        public void TakeOver(FoldPart other)
        {
            Items.TakeOver(other.Items, editor.TextLength);
            HideLines();
            editor.TellFolds();
        }

        /// <summary>Folds the smallest part around a line that is not folded yet.</summary>
        public bool CloseAround(int index) => Items.TryFindAround(index, editor.Root, out var fold) && Close([fold]);

        public void CloseAll() => Close(Items.Found);

        /// <summary>Folds what begins at a line, or shows it again.</summary>
        /// <returns>Whether there is something.</returns>
        public bool Toggle(int index)
        {
            var end = TextNode.GetLine(editor.Root, index).End;
            return Items.IsClosed(end) ? Open(end, end) : Items.TryFind(index, out var fold) && Close([fold]);
        }

        private bool Close(ReadOnlySpan<TextFold> folds)
        {
            var hasClosed = false;
            foreach (var fold in folds)
            {
                if (fold.LastLineIndex > fold.FirstLineIndex)
                {
                    hasClosed |= Items.Close(new ClosedFold(TextNode.GetLine(editor.Root, fold.FirstLineIndex).End, TextNode.GetLine(editor.Root, fold.LastLineIndex).End));
                }
            }

            if (!hasClosed)
            {
                return false;
            }

            editor.KeepPlace();
            HideLines();
            Leave();
            editor.TellFolds();
            return true;
        }

        /// <summary>Opens each part that begins in a range of the text, or hides something of it.</summary>
        public bool Open(int start, int end)
        {
            var hasOpened = false;
            for (var i = Items.Closed.Length - 1; i >= 0; i--)
            {
                var fold = Items.Closed[i];
                if (fold.Start <= end && fold.End >= start)
                {
                    if (!hasOpened)
                    {
                        editor.KeepPlace();
                        hasOpened = true;
                    }

                    Items.Open(i);
                    ShowHidden(new TextRange(fold.Start, fold.End));
                }
            }

            if (hasOpened)
            {
                // Those inside it are still folded.
                HideLines();
                editor.TellFolds();
            }

            return hasOpened;
        }

        /// <summary>Hides the lines of all parts that are folded, as far as they are not hidden yet.</summary>
        public void HideLines()
        {
            if (!editor.HasLook)
            {
                return;
            }

            var (first, last) = (0, -1);
            foreach (var fold in Items.Closed)
            {
                var (start, end) = (editor.Lines.GetLineIndex(fold.Start) + 1, editor.Lines.GetLineIndex(fold.End));
                if (start > last + 1)
                {
                    Hide(first, last);
                    (first, last) = (start, end);
                }

                last = Math.Max(last, end);
            }

            Hide(first, last);
            if (editor._kept is var (anchor, place) && editor.Lines.IsHidden(anchor.Line) && editor.Lines.TryGetPrevious(anchor.Line, out var shown))
            {
                editor._kept = (new EditorAnchor(shown, 0, 0), place);
            }

            void Hide(int first, int last)
            {
                if (last >= first && editor.Lines.GetTop(last + 1) > editor.Lines.GetTop(first))
                {
                    editor.Lines.SetHidden(first, last + 1 - first, isHidden: true);
                }
            }
        }

        /// <summary>Shows the lines of a part that is not folded any more.</summary>
        private void ShowHidden(TextRange range)
        {
            var (first, last) = (editor.Lines.GetLineIndex(range.Start) + 1, editor.Lines.GetLineIndex(range.End));
            if (editor.HasLook && last >= first)
            {
                editor.Lines.SetHidden(first, last + 1 - first, isHidden: false);
            }
        }

        /// <summary>Puts the carets that are in what was just folded at the end of the line above it.</summary>
        private void Leave()
        {
            using var buffer = new PooledBuffer<EditorSelection>(editor.CaretList.Count);
            var hasMoved = false;
            for (var i = 0; i < buffer.Length; i++)
            {
                var item = editor.CaretList.Items[i];
                var (anchor, caret) = (Leave(item.Anchor), Leave(item.Caret.Index));
                hasMoved |= anchor != item.Anchor || caret != item.Caret.Index;
                buffer.Span[i] = anchor == item.Anchor && caret == item.Caret.Index ? item : new EditorSelection(caret);
            }

            if (hasMoved)
            {
                editor.SetCarets(buffer.Span, editor.CaretList.MainIndex, reveals: false);
            }

            int Leave(int position)
            {
                // From the last one to the first one: the line above one can be hidden by another one before it.
                var folds = Items.Closed;
                for (var i = folds.Length - 1; i >= 0; i--)
                {
                    position = position > folds[i].Start && position <= folds[i].End ? folds[i].Start : position;
                }

                return position;
            }
        }

        /// <summary>Opens what is folded around a caret, so that somebody sees where the caret is. A selection can go over it.</summary>
        public void OpenAtCarets()
        {
            var hasOpened = false;
            for (var i = Items.Closed.Length - 1; i >= 0; i--)
            {
                var fold = Items.Closed[i];
                var items = editor.CaretList.Items;
                for (var at = editor.FindCaret(fold.Start); at < items.Length && items[at].Start <= fold.End; at++)
                {
                    if (IsInside(items[at].Anchor, fold) || IsInside(items[at].Caret.Index, fold))
                    {
                        if (!hasOpened)
                        {
                            editor.KeepPlace();
                            hasOpened = true;
                        }

                        Items.Open(i);
                        ShowHidden(new TextRange(fold.Start, fold.End));
                        break;
                    }
                }
            }

            if (hasOpened)
            {
                HideLines();
                editor.TellFolds();
            }

            static bool IsInside(int position, ClosedFold fold) => position > fold.Start && position <= fold.End;
        }

        /// <summary>Goes with the changes of the text.</summary>
        public void Move(ReadOnlySpan<TextChange> changes)
        {
            if (Items.Found.IsEmpty && Items.Closed.IsEmpty)
            {
                return;
            }

            var opened = Items.Apply(changes, editor.Root, out var isTouched);
            foreach (var range in opened)
            {
                ShowHidden(range);
            }

            if (!opened.IsEmpty || isTouched)
            {
                HideLines();
            }

            editor.TellFolds();
        }

        /// <summary>A part of the file has come. Nobody writes, so there is no pause. While a long one comes, there is one after each part.</summary>
        public void HurryAfterRead(bool isWhole)
        {
            if (isWhole || editor.TextLength <= QuickLength)
            {
                End();
                Version = -1;
            }
        }

        /// <summary>It is another text.</summary>
        public void Forget()
        {
            End();
            Version = -1;
            if (!Items.Found.IsEmpty || !Items.Closed.IsEmpty)
            {
                Items.Clear();
                editor.TellFolds();
            }
        }

        // ---- Finding

        /// <summary>Finds what can be folded, when the text has changed since the last time. For a long text, another thread does.</summary>
        public void Update(Application application)
        {
            if (Finder is null || _job is not null || Version == editor._version || _timer is { IsRunning: true })
            {
                return;
            }

            if (Version < 0)
            {
                Find(application);
                return;
            }

            // Each letter begins the pause again.
            _timer ??= new UITimer(s_pause, Find);
            _timer.Start();
        }

        private void Find()
        {
            if (editor.SystemWindow?.Application is { } application)
            {
                editor.Sync();
                Find(application);
            }
        }

        private void Find(Application application)
        {
            if (_job is not null || Finder is not { } finder)
            {
                return;
            }

            var snapshot = editor._shownDocument!.CurrentSnapshot;
            if (!finder.IsQuick || snapshot.Length > QuickLength)
            {
                _job = new FoldJob(this, editor, application, finder, snapshot);
                _ = Task.Run(_job.Run);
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
                Version = snapshot.Version;
                application.Dispatcher.Post(static state => state.Part.Fail(state.Finder, state.Exception), (Part: this, Finder: finder, Exception: exception));
                return;
            }

            Take(folds, snapshot);
        }

        /// <summary>The app hears of an error in a finder as of any other one, and the finder is not asked again.</summary>
        private void Fail(ITextFoldFinder finder, Exception exception)
        {
            if (ReferenceEquals(Finder, finder))
            {
                editor.FoldFinder = null;
            }

            ExceptionDispatchInfo.Throw(exception);
        }

        /// <summary>Ends the work, because nobody sees the editor any more or it is about something else now.</summary>
        public void End()
        {
            _job?.Cancel();
            _job = null;
            _timer?.Stop();
            _timer = null;
        }

        private sealed class FoldJob(FoldPart owner, DocumentEditor editor, Application application, ITextFoldFinder finder, TextSnapshot snapshot)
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
                editor.Sync();
                if (!ReferenceEquals(owner._job, this))
                {
                    return;
                }

                owner._job = null;
                if (_error is not null)
                {
                    owner.Fail(finder, _error);
                }

                owner.Take(_folds, snapshot);
            }
        }

        private void Take(List<TextFold> folds, TextSnapshot snapshot)
        {
            if (!editor._shownDocument!.TryGetChanges(snapshot, out var changes))
            {
                // It is another text now.
                Version = -1;
                editor.Surface.Invalidate();
                return;
            }

            Version = snapshot.Version;
            var opened = Items.Set(folds, changes, editor.Root, out var isOther);
            if (!isOther)
            {
                // Most changes of a text leave its parts as they are.
                if (Version != editor._version)
                {
                    // Somebody has written meanwhile, so it looks again after a pause.
                    editor.Surface.Invalidate();
                }

                return;
            }

            editor.KeepPlace();
            foreach (var range in opened)
            {
                ShowHidden(range);
            }

            HideLines();
            Leave();
            editor.TellFolds();
        }
    }
}
