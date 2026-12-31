// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Mcp;

// The end of the application. Its logs go with it, and the last moment is what somebody looks for in a recording. So who follows the frames gets the rest without asking.
partial class InspectedApp
{
    // Where the reader is in the frames of each window.
    private readonly Dictionary<NodeRef, FrameLog.Cursor> _told = [];

    // Ends with the last turn of the UI thread. It still takes a question after this, and nobody answers it.
    private readonly TaskCompletionSource _lastTurn = new(TaskCreationOptions.RunContinuationsAsynchronously);

    // The streams that tell the rest.
    private readonly List<Task> _following = [];

    /// <summary>Ends each question that the UI thread has not begun. Who waits for its answer reads nothing else, and would miss the rest.</summary>
    internal void EndQuestions() => _lastTurn.TrySetResult();

    /// <summary>Waits until each stream that follows the frames has told the rest, and the reader has it.</summary>
    public Task WaitForLastAsync()
    {
        lock (_lock)
        {
            return Task.WhenAll([.. _following]);
        }
    }

    /// <summary>Remembers what a reader has got.</summary>
    private void Remember(NodeRef window, in FrameLog.Cursor next)
    {
        lock (_lock)
        {
            // Of two answers at the same time, the later one can be the older one.
            var last = _told.GetValueOrDefault(window);
            _told[window] = new FrameLog.Cursor(Math.Max(last.Scenes, next.Scenes), Math.Max(last.Frames, next.Frames), Math.Max(last.GpuTimes, next.GpuTimes), Math.Max(last.ShownTimes, next.ShownTimes));
        }
    }

    /// <summary>Reads the frames of a window that the reader has not asked for, before the window closes.</summary>
    internal IEnumerable<LastPage> ReadLastFrames(Window window)
    {
        if (AppInspector.Find(application)?.Frames is not { } frames)
        {
            yield break;
        }

        var node = window.GetNodeRef();
        FrameLog.Cursor next;
        lock (_lock)
        {
            next = _told.GetValueOrDefault(node);
        }

        // The window thread can still draw, so this ends with what is there now.
        for (var i = 0; i < FrameRing<int>.Capacity / MaxFrameEntries + 1 && frames.Read(node, next, MaxFrameEntries) is { } page; i++)
        {
            if (page.Scenes.Length + page.Frames.Length + page.GpuTimes.Length + page.ShownTimes.Length > 0)
            {
                yield return new LastPage(node.ToString(), CreatePage(frames, page));
            }

            next = page.Next;
            if (!page.HasMore)
            {
                break;
            }
        }
    }

    /// <summary>Reads all changes that the application still has, the newest page first. The reader has most of them, and knows them by their number.</summary>
    internal static IEnumerable<LastPage> ReadLastChanges(AppInspector inspector)
    {
        var entries = inspector.Changes.GetEntries();
        var (changes, size) = (new List<ChangeInfo>(), 0);
        for (var i = entries.Length - 1; i >= 0; i--)
        {
            var change = CreateChange(entries[i]);
            size += GetSize(change);
            if (changes.Count > 0 && size > MaxPageBytes)
            {
                yield return Take();
                size = GetSize(change);
            }

            changes.Add(change);
        }

        if (changes.Count > 0)
        {
            yield return Take();
        }

        LastPage Take()
        {
            changes.Reverse();
            var page = new LastPage(Changes: changes);
            changes = [];
            return page;
        }
    }
}
