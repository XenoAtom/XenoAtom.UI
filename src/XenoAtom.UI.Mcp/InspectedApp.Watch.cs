// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Mcp;

// What a window of another process needs that shows an app all the time: to hear of changes, and numbers instead of text.
partial class InspectedApp
{
    // A person does not read faster, and an app that changes all the time has other work.
    private static readonly TimeSpan s_timeBetweenStates = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan s_timeBetweenLiveStates = TimeSpan.FromMilliseconds(40);

    // A scene has about 400 bytes in JSON, a frame 300 and a time 40. A page has at most as many of each.
    private const int MaxFrameEntries = 60;

    public async IAsyncEnumerable<AppState> WatchAsync(WatchRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var watcher = new AppWatcher(application, request, this);
        var following = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (request.HasFrames)
        {
            lock (_lock)
            {
                _following.Add(following.Task);
            }
        }

        try
        {
            AppState? last = null;
            var isListening = false;
            while (true)
            {
                // The end comes after all that was told before it.
                var hasEnded = watcher.HasEnded;
                while (watcher.TakeLast() is { } page)
                {
                    yield return (last ?? new AppState([], 0, 0)) with { Last = page };
                }

                if (hasEnded)
                {
                    if (request.HasFrames && !watcher.HasLost)
                    {
                        yield return (last ?? new AppState([], 0, 0)) with { Last = new LastPage(IsEnd: true) };

                        // The last answer of a stream is sent after the stream has ended, and the connection can close before it. So this waits until the reader
                        // leaves, which says that it has got all.
                        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                    }

                    yield break;
                }

                if (await ReadAsync(last).ConfigureAwait(false) is { } state && (last is null || !AreEqual(state, last)))
                {
                    yield return last = state;
                }

                await watcher.PauseAsync(request.IsLive ? s_timeBetweenLiveStates : s_timeBetweenStates, cancellationToken).ConfigureAwait(false);
                if (isListening)
                {
                    await watcher.WaitAsync(cancellationToken).ConfigureAwait(false);
                }
            }

            async Task<AppState?> ReadAsync(AppState? before)
            {
                if (before is not null && watcher.Hanging is var (text, time))
                {
                    return Hang(before, text, time);
                }

                if (before is { Activity: null } && !watcher.TakeChange())
                {
                    // Only the window thread has done something, and the UI thread can rest.
                    return before with { Frames = CountFrames(), Agents = _desk.Changes };
                }

                // When the UI thread is found hanging, there is no reason to wait for the whole patience.
                using var asking = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                watcher.Asking = asking;
                try
                {
                    var state = await CallAsync(
                        inspector =>
                        {
                            if (!isListening)
                            {
                                watcher.Start();
                                isListening = true;
                            }

                            return watcher.Read(inspector);
                        },
                        asking.Token).ConfigureAwait(false);
                    return state with { Frames = CountFrames(), Agents = _desk.Changes };
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    // When the UI thread is back already, it is asked again.
                    watcher.TellChange();
                    return watcher.Hanging is var (what, since) ? Hang(before ?? new AppState([], 0, 0), what, since) : null;
                }
                catch (JsonRpcException exception) when (exception.Code == JsonRpcErrorCodes.Unavailable && isListening)
                {
                    // The UI thread takes no more questions, and tells its end right after this.
                    await watcher.PauseAsync(options.Patience, cancellationToken).ConfigureAwait(false);
                    if (!watcher.HasEnded)
                    {
                        throw;
                    }

                    return null;
                }
                catch (JsonRpcException exception) when (exception.Code is InspectedAppErrors.NotAnswering or InspectedAppErrors.Unknown)
                {
                    // It is asked again, each time with the whole patience.
                    var (activity, duration) = application.Changes?.GetActivity() ?? (AppWatcher.UnknownWork, options.Patience);
                    watcher.TellChange();
                    return Hang(before ?? new AppState([], 0, 0), activity, duration > options.Patience ? duration : options.Patience);
                }
                finally
                {
                    watcher.Asking = null;
                }
            }
        }
        finally
        {
            _ = McpEndpoint.RunLastAsync(application, watcher.Stop);
            lock (_lock)
            {
                _following.Remove(following.Task);
            }

            following.SetResult();
        }

        static AppState Hang(AppState state, string activity, TimeSpan time) => state with { Activity = activity, ActivitySeconds = Math.Round(time.TotalSeconds, 1) };

        long CountFrames() => request.HasFrames ? AppInspector.Find(application)?.Frames.CountFrames() ?? 0 : 0;
    }

    private static bool AreEqual(AppState one, AppState other) => one.Windows.SequenceEqual(other.Windows) && one with { Windows = other.Windows } == other;

    public Task<FramePage> GetFramesAsync(FrameQuery query, CancellationToken cancellationToken = default)
    {
        // This is not the UI thread, which can hang.
        if (AppInspector.Find(application)?.Frames is not { } frames)
        {
            return Task.FromResult(new FramePage(0, [], [], [], [], 0, 0, 0, 0));
        }

        var after = new FrameLog.Cursor(Verify(query.Scenes), Verify(query.Frames), Verify(query.GpuTimes), Verify(query.ShownTimes));
        var now = GetMicroseconds(frames.GetTime(application.TimeProvider.GetTimestamp()));
        if (frames.Read(ParseNode(query.Window), after, MaxFrameEntries) is not { } page)
        {
            if (!frames.IsListening)
            {
                // The UI thread starts the log when it has time after the connection.
                return Task.FromResult(new FramePage(now, [], [], [], [], 0, 0, 0, 0));
            }

            throw new JsonRpcException(InspectedAppErrors.NotFound, $"There are no frames of {query.Window}. It is no window, or it has closed.");
        }

        Remember(ParseNode(query.Window), page.Next);
        return Task.FromResult(CreatePage(frames, page) with { Now = now });

        static long Verify(long number) => number >= 0 ? number : throw new JsonRpcException(InspectedAppErrors.Refused, "A place in the log is not negative.");
    }

    private FramePage CreatePage(FrameLog frames, FrameLog.Page page)
    {
        return new FramePage(
            GetMicroseconds(frames.GetTime(application.TimeProvider.GetTimestamp())),
            [.. page.Scenes.Select(CreateScene)],
            [.. page.Frames.Select(CreateFrame)],
            [.. page.GpuTimes.Select(CreateTime)],
            [.. page.ShownTimes.Select(CreateTime)],
            page.Next.Scenes,
            page.Next.Frames,
            page.Next.GpuTimes,
            page.Next.ShownTimes,
            page.HasMore,
            page.HasLost);

        SceneInfo CreateScene(FrameLog.SceneEntry scene) => new(
            scene.Scene,
            GetMicroseconds(frames.GetTime(scene.End)),
            GetMicroseconds(scene.Time),
            GetMicroseconds(scene.MeasureTime),
            GetMicroseconds(scene.ArrangeTime),
            GetMicroseconds(scene.RecordTime),
            scene.Rounds,
            scene.Measured,
            scene.Arranged,
            scene.RecordedGroups,
            scene.Groups,
            scene.AllocatedBytes,
            GetText(scene.SlowestGroup.Target),
            GetMicroseconds(scene.SlowestGroup.Time),
            scene.HasInput ? scene.Input?.ToString() ?? "Text" : null,
            GetMicroseconds(scene.InputTime),
            GetMicroseconds(scene.HandlerStart),
            GetMicroseconds(scene.HandlerTime));

        FrameInfo CreateFrame(FrameLog.FrameEntry frame) => new(
            frame.Frame,
            frame.Scene,
            GetMicroseconds(frames.GetTime(frame.End)),
            GetMicroseconds(frame.DrawTime),
            GetMicroseconds(frame.PresentTime),
            GetMicroseconds(frame.Interval),
            frame.AllocatedBytes,
            frame.IsShown,
            frame.IsMoving,
            frame.MissesRows,
            frame.IsOfPopup,
            frame.Drawing.DrawnPixels,
            frame.Drawing.WindowPixels,
            frame.Drawing.DrawCalls);

        static FrameTime CreateTime(FrameLog.TimeEntry time) => new(time.Frame, GetMicroseconds(time.Time));
    }

    private static long GetMicroseconds(TimeSpan time) => (long)Math.Round(time.TotalMicroseconds);

    public Task<ChangePage> GetChangesAsync(ChangeQuery query, CancellationToken cancellationToken = default) => CallAsync(
        inspector =>
        {
            IReadOnlyList<ChangeEntry> entries = inspector.Changes.GetEntries();
            var oldest = entries.Count == 0 ? 0 : entries[0].Number;
            if (query.Window is not null)
            {
                entries = ChangeWriter.SelectScene(entries, Resolve(inspector, query.Window).Number, query.Scene);
            }

            var changes = new List<ChangeInfo>();
            var size = 0;
            foreach (var entry in entries)
            {
                if (entry.Number <= query.After)
                {
                    continue;
                }

                var change = CreateChange(entry);
                size += GetSize(change);
                if (changes.Count > 0 && size > MaxPageBytes)
                {
                    return new ChangePage(changes, oldest, HasMore: true);
                }

                changes.Add(change);
            }

            return new ChangePage(changes, oldest);
        },
        cancellationToken);

    private static int GetSize(ChangeInfo change) => 450 + GetSize(change.Subject) + GetSize(change.Id) + GetSize(change.Name) + GetSize(change.OldValue) + GetSize(change.NewValue);

    private static ChangeInfo CreateChange(ChangeEntry entry) => new(
        entry.Number,
        entry.Cause,
        entry.Kind.ToString(),
        Cut(entry.Subject, MaxTextLength)!,
        GetText(entry.Target),
        entry.Window,
        Cut(entry.Id, MaxTextLength),
        Cut(entry.Name, MaxTextLength),
        Cut(entry.OldValue, MaxTextLength),
        Cut(entry.NewValue, MaxTextLength),
        entry.IsSecret,
        entry.Run == RunKind.None ? null : entry.Run.ToString(),
        entry.Writer == RunKind.None ? null : entry.Writer.ToString(),
        GetText(entry.WriterTarget),
        entry.IsRepeat,
        entry.Visuals,
        entry.Scene,
        GetMicroseconds(entry.Time));
}
