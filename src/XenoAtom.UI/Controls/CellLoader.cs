// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Asks the sources of a <see cref="CellGrid"/> for the cells near the view that are not here yet.</summary>
internal sealed class CellLoader(CellSurface surface)
{
    // One that is canceled counts until it has ended. So a source that is slow to give up is not asked for each place that the user passes.
    private const int MostRequests = 3;

    // With so few rows or columns between two parts, both come with one request.
    private const int JoinedGap = 32;

    private readonly List<Request> _requests = [];

    // What was asked and is still not here. Nobody asks again until something changes.
    private readonly List<Missing> _missing = [];
    private readonly List<(CellSource Source, CellRange Range)> _needed = [];
    private readonly List<CellRange> _waiting = [];
    private bool _isPosted;

    /// <summary>Looks soon which cells are needed: after the frame, because the code of the app has no place in the middle of it.</summary>
    public void Post()
    {
        if (!_isPosted && surface.SystemWindow?.Application is { } application)
        {
            _isPosted = true;
            application.Dispatcher.Post(static loader => loader.Update(), this);
        }
    }

    /// <summary>The grid is no longer in a window.</summary>
    public void Stop()
    {
        foreach (var request in _requests.ToArray())
        {
            Cancel(request);
        }

        _missing.Clear();
        (surface.Grid.IsLoading, surface.Grid.LoadError) = (false, null);
    }

    /// <summary>Gets whether a cell that is not here could not be loaded.</summary>
    public bool HasFailed(CellSource source, CellPosition cell)
    {
        foreach (var missing in _missing)
        {
            if (missing.Error is not null && ReferenceEquals(missing.Source, source) && missing.Range.Contains(cell))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Asks again for a cell that could not be loaded, and for those that were asked with it.</summary>
    /// <returns>Whether it was one.</returns>
    public bool Retry(CellSource source, CellPosition cell)
    {
        for (var i = _missing.Count - 1; i >= 0; i--)
        {
            if (_missing[i] is { Error: not null } missing && ReferenceEquals(missing.Source, source) && missing.Range.Contains(cell))
            {
                Forget(i);
                Post();
                return true;
            }
        }

        return false;
    }

    private void Update()
    {
        _isPosted = false;
        if (surface.SystemWindow is null)
        {
            return;
        }

        using var untracked = Run.Untracked();
        for (var i = _missing.Count - 1; i >= 0; i--)
        {
            _missing[i].IsNeeded = false;
            if (_missing[i].HasChanged())
            {
                Forget(i);
            }
        }

        foreach (var request in _requests)
        {
            request.IsNeeded = false;
        }

        _needed.Clear();
        var isLoading = false;
        foreach (var pane in surface.Panes)
        {
            if (pane?.Source is { } source)
            {
                isLoading |= FindNeeded(pane, source);
            }
        }

        // One that was canceled can end at once, and leave the list.
        for (var i = _requests.Count - 1; i >= 0; i--)
        {
            if (i < _requests.Count && _requests[i] is { IsNeeded: false } request)
            {
                Cancel(request);
            }
        }

        Exception? error = null;
        for (var i = _missing.Count - 1; i >= 0; i--)
        {
            if (!_missing[i].IsNeeded)
            {
                // Somebody who comes back there asks again.
                _missing.RemoveAt(i);
            }
            else
            {
                error = _missing[i].Error ?? error;
            }
        }

        (surface.Grid.IsLoading, surface.Grid.LoadError) = (isLoading, error);
        foreach (var (source, range) in _needed)
        {
            if (_requests.Count < MostRequests)
            {
                var request = new Request(source, range);
                _requests.Add(request);
                Ask(request);
            }
        }
    }

    /// <summary>Finds what nobody has asked for yet in a part, as few ranges.</summary>
    /// <returns>Whether some of its cells are on their way, or will be.</returns>
    private bool FindNeeded(CellPane pane, CellSource source)
    {
        var (isLoading, rows, columns) = (false, (List<(int Start, int End)>?)null, (List<(int Start, int End)>?)null);
        foreach (var tile in pane.Tiles)
        {
            if (!tile.IsWaiting)
            {
                continue;
            }

            _waiting.Clear();
            tile.GetWaiting(_waiting);
            foreach (var range in _waiting)
            {
                if (IsMissing(source, range))
                {
                    continue;
                }

                isLoading = true;
                if (!IsRequested(source, range))
                {
                    (rows ??= []).Add((range.Row, range.RowEnd));
                    (columns ??= []).Add((range.Column, range.ColumnEnd));
                }
            }
        }

        if (rows is not null && columns is not null)
        {
            Join(rows);
            Join(columns);
            foreach (var (row, rowEnd) in rows)
            {
                foreach (var (column, columnEnd) in columns)
                {
                    _needed.Add((source, CellRange.FromEnds(row, column, rowEnd, columnEnd)));
                }
            }
        }

        return isLoading;
    }

    private bool IsMissing(CellSource source, CellRange range)
    {
        foreach (var missing in _missing)
        {
            if (ReferenceEquals(missing.Source, source) && missing.Range.Contains(range))
            {
                return missing.IsNeeded = true;
            }
        }

        return false;
    }

    private bool IsRequested(CellSource source, CellRange range)
    {
        var isRequested = false;
        foreach (var request in _requests)
        {
            if (!request.IsCanceled && ReferenceEquals(request.Source, source) && request.Range.Intersect(range) is not null)
            {
                request.IsNeeded = true;
                isRequested |= request.Range.Contains(range);
            }
        }

        return isRequested;
    }

    private static void Join(List<(int Start, int End)> runs)
    {
        runs.Sort();
        var count = 1;
        for (var i = 1; i < runs.Count; i++)
        {
            var (last, next) = (runs[count - 1], runs[i]);
            if (next.Start - last.End <= JoinedGap)
            {
                runs[count - 1] = (last.Start, Math.Max(last.End, next.End));
            }
            else
            {
                runs[count++] = next;
            }
        }

        runs.RemoveRange(count, runs.Count - count);
    }

    private static void Cancel(Request request)
    {
        if (!request.IsCanceled)
        {
            request.IsCanceled = true;
            request.Work.Cancel();
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private async void Ask(Request request)
    {
        var (source, range) = (request.Source, request.Range);
        Exception? error = null;
        try
        {
            // Also what is there at once comes after the one who asks has done his work.
            await Task.Yield();
            await source.LoadAsync(range, request.Work.Token);
        }
        catch (Exception exception)
        {
            error = exception;
        }

        _requests.Remove(request);
        request.Work.Dispose();
        if (!request.IsCanceled && surface.SystemWindow is not null)
        {
            if (error is null)
            {
                // Everybody who shows them hears of it, also a screen reader and another grid.
                source.Invalidate(range);
            }

            if (error is not null || IsStillWaiting(source, range))
            {
                _missing.Add(new Missing(source, range, error));
                surface.Redraw(source, range);
            }
        }

        Post();
    }

    /// <summary>Gets whether cells near the view are not here, although the source had all the time it wanted.</summary>
    private bool IsStillWaiting(CellSource source, CellRange asked)
    {
        foreach (var pane in surface.Panes)
        {
            foreach (var tile in pane is null || !ReferenceEquals(pane.Source, source) ? [] : pane.Tiles)
            {
                _waiting.Clear();
                tile.GetWaiting(_waiting);
                foreach (var range in _waiting)
                {
                    if (range.Intersect(asked) is { } both && source.FindMissing(both) is not null)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private void Forget(int index)
    {
        var missing = _missing[index];
        _missing.RemoveAt(index);
        if (missing.Error is not null)
        {
            // The sign of the failure goes.
            surface.Redraw(missing.Source, missing.Range);
        }
    }

    private sealed class Request(CellSource source, CellRange range)
    {
        public CellSource Source => source;

        public CellRange Range => range;

        public CancellationTokenSource Work { get; } = new();

        public bool IsNeeded { get; set; } = true;

        public bool IsCanceled { get; set; }
    }

    private sealed class Missing
    {
        private long _position = -1;

        public Missing(CellSource source, CellRange range, Exception? error)
        {
            (Source, Range, Error) = (source, range, error);
            source.TryGetChanges(ref _position, out _);
        }

        public CellSource Source { get; }

        public CellRange Range { get; }

        public Exception? Error { get; }

        public bool IsNeeded { get; set; }

        /// <summary>Gets whether the source has said something new about these cells.</summary>
        public bool HasChanged()
        {
            if (!Source.TryGetChanges(ref _position, out var changes))
            {
                return true;
            }

            foreach (var change in changes)
            {
                if (change.Intersect(Range) is not null)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
