// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.JsonRpc;
using XenoAtom.UI.Mcp.Recordings;

namespace XenoAtom.UI.Mcp.Server;

/// <summary>Keeps the frames and the changes of an app from the start of a recording on, also after the end of the app.</summary>
internal sealed class Recorder
{
    // The tools and the stream of the app both use the run.
    private readonly SemaphoreSlim _turn = new(1);
    private readonly AppRun _run;
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private AppState? _state;
    private IReadOnlyList<RecordedNode> _nodes = [];

    private Recorder(InspectedAppEntry entry, IInspectedApp app)
    {
        Entry = entry;
        _run = new AppRun(new RunningApp(entry.Key, entry.Name, 0, default, ""), CancellationToken.None) { Client = app };
    }

    /// <summary>Gets the app.</summary>
    public InspectedAppEntry Entry { get; }

    /// <summary>Gets when it has begun.</summary>
    public DateTimeOffset Start { get; } = TimeProvider.System.GetLocalNow();

    /// <summary>Gets why nothing new comes any more, as a sentence, or <see langword="null"/>.</summary>
    public string? End { get; private set; }

    /// <summary>Begins to record, and waits until the app has told its first state.</summary>
    /// <exception cref="JsonRpcException">The app hangs, or is gone.</exception>
    public static async Task<Recorder> StartAsync(InspectedAppEntry entry, IInspectedApp app, CancellationToken cancellationToken)
    {
        var recorder = new Recorder(entry, app);
        try
        {
            recorder._nodes = await recorder._run.ReadNodesAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
            _ = Task.Run(recorder.FollowAsync, CancellationToken.None);
            await recorder._started.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            return recorder;
        }
        catch
        {
            recorder.Stop();
            throw;
        }
    }

    /// <summary>Reads once what the app still has, for somebody who has not recorded before.</summary>
    public static async Task<RecordingDraft> ReadAsync(InspectedAppEntry entry, IInspectedApp app, CancellationToken cancellationToken)
    {
        var recorder = new Recorder(entry, app);
        try
        {
            recorder._nodes = await recorder._run.ReadNodesAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
            await foreach (var state in app.WatchAsync(new WatchRequest(), cancellationToken).ConfigureAwait(false))
            {
                recorder._state = state;
                break;
            }

            return await recorder.CreateDraftAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            recorder.Stop();
        }
    }

    /// <summary>Ends the recording. What it has goes.</summary>
    public void Stop() => _run.End();

    /// <summary>Reads what a file would have now.</summary>
    public async Task<RecordingDraft> CreateDraftAsync(CancellationToken cancellationToken)
    {
        await _turn.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await _run.CreateDraftAsync(() => _state?.Windows ?? [], () => _nodes, IsExpected).ConfigureAwait(false);
        }
        finally
        {
            _turn.Release();
        }
    }

    /// <summary>Uses the frames that were kept, with the newest ones of the app.</summary>
    public async Task<T> UseAsync<T>(string window, Func<AppRun, FrameHistory, Task<T>> use, CancellationToken cancellationToken)
    {
        await _turn.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var history = _run.GetHistory(window);
            await _run.ReadFramesAsync(history).ConfigureAwait(false);
            return await use(_run, history).ConfigureAwait(false);
        }
        finally
        {
            _turn.Release();
        }
    }

    private async Task FollowAsync()
    {
        const string Ended = "The app has ended.";
        const string EndedAtOnce = "The app has ended without telling its last moment, as one that is killed does: up to a quarter of a second before the end can be missing.";
        var hasAll = false;
        try
        {
            await foreach (var state in _run.Client!.WatchAsync(new WatchRequest(HasFrames: true), _run.Token).ConfigureAwait(false))
            {
                await _turn.WaitAsync(_run.Token).ConfigureAwait(false);
                try
                {
                    if (state.Last is { } last)
                    {
                        _run.Add(last);
                        hasAll = last.IsEnd;
                        if (hasAll)
                        {
                            // The app waits for this.
                            break;
                        }

                        continue;
                    }

                    _state = state;
                    await _run.ReadAllFramesAsync(state.Windows).ConfigureAwait(false);
                    await _run.KeepChangesAsync(state.Change, static () => true).ConfigureAwait(false);
                }
                catch (JsonRpcException)
                {
                    // It hangs or ends. The stream tells which, and brings the rest.
                }
                finally
                {
                    _turn.Release();
                    _started.TrySetResult();
                }
            }

            End = hasAll ? Ended : EndedAtOnce;
            _started.TrySetException(new UIToolException(End));
        }
        catch (Exception exception)
        {
            // Nobody awaits this task. Whoever saves the recording is told.
            End = hasAll ? Ended : IsExpected(exception) ? EndedAtOnce : $"The recording has stopped: {exception.Message}";
            _started.TrySetException(exception is JsonRpcException ? exception : new UIToolException(End));
        }
    }

    private static bool IsExpected(Exception exception) => exception is JsonRpcException or OperationCanceledException or IOException or ObjectDisposedException;
}
