// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.


using XenoAtom.JsonRpc;
using XenoAtom.Reactive;

namespace XenoAtom.UI.Mcp.Recordings;

/// <summary>
/// One run of an app, or one recording, and what was read of it. This stays after the end of the connection. Each app that somebody chooses gets a new one, so nothing
/// of the one before can come into it. One thread at a time uses it: for the inspector that is its UI thread, so each await comes back to where it was.
/// </summary>
internal sealed class AppRun
{
    // The app has a limit of its own, and a file has room for as many.
    private const int MostNodes = RecordingFile.MaxEntries;

    // An app can write changes faster than they are read, and then the end of its log is never reached.
    private const int MostPages = 200;

    private readonly CancellationTokenSource _connected;

    /// <param name="app">The app.</param>
    /// <param name="end">The end of the inspector.</param>
    public AppRun(RunningApp app, CancellationToken end)
    {
        App = app;
        _connected = CancellationTokenSource.CreateLinkedTokenSource(end);
        Token = _connected.Token;
    }

    public RunningApp App { get; }

    /// <summary>Gets what is canceled when the connection ends.</summary>
    public CancellationToken Token { get; }

    /// <summary>Gets or sets what answers, or <see langword="null"/> before the connection is there.</summary>
    public IInspectedApp? Client { get; set; }

    public bool CanAsk => Client is not null && !Token.IsCancellationRequested;

    /// <summary>Gets the frames of each window that somebody has looked at, or that were recorded.</summary>
    public BindableList<FrameHistory> Histories { get; } = [];

    /// <summary>Gets the changes since the recording was turned on, without values: a value can become a secret later, and then nobody tells it to the inspector.</summary>
    public List<ChangeInfo> Kept { get; } = [];

    /// <summary>Gets or sets whether <see cref="Kept"/> is being read.</summary>
    public bool IsKeeping { get; set; }

    /// <summary>Gets or sets whether the frames are being read.</summary>
    public bool IsReadingFrames { get; set; }

    /// <summary>Gets or sets whether the app has said that there are more frames.</summary>
    public bool HasNewFrames { get; set; }

    /// <summary>Asks the app.</summary>
    /// <exception cref="OperationCanceledException">The connection has ended, also when the answer has come before that.</exception>
    /// <exception cref="IOException">There is no connection.</exception>
    public async Task<T> AskAsync<T>(Func<IInspectedApp, CancellationToken, Task<T>> ask)
    {
        Token.ThrowIfCancellationRequested();
        var answer = await ask(Client ?? throw new IOException("There is no connection to the app."), Token).ConfigureAwait(true);
        Token.ThrowIfCancellationRequested();
        return answer;
    }

    /// <summary>Ends the connection.</summary>
    public void End()
    {
        _connected.Cancel();
        _connected.Dispose();
    }

    /// <summary>Gets the frames of a window.</summary>
    public FrameHistory GetHistory(string window)
    {
        if (Find() is not { } history)
        {
            Histories.Add(history = new FrameHistory(window));
        }

        return history;

        FrameHistory? Find()
        {
            foreach (var history in Histories)
            {
                if (history.Window == window)
                {
                    return history;
                }
            }

            return null;
        }
    }

    /// <summary>Reads the frames that are new.</summary>
    public async Task ReadFramesAsync(FrameHistory history)
    {
        FramePage page;
        do
        {
            page = await AskAsync((client, token) => client.GetFramesAsync(history.Next, token)).ConfigureAwait(true);
            history.Add(page);
        }
        while (page.HasMore);
    }

    /// <summary>Reads the frames of all windows that are new.</summary>
    /// <param name="windows">The windows that are open.</param>
    public async Task ReadAllFramesAsync(IEnumerable<WindowInfo> windows)
    {
        foreach (var window in windows)
        {
            try
            {
                await ReadFramesAsync(GetHistory(window.Window)).ConfigureAwait(true);
            }
            catch (JsonRpcException exception) when (exception.Code == InspectedAppErrors.NotFound)
            {
                // It has closed meanwhile. Its frames until now stay.
            }
        }
    }

    /// <summary>Adds the changes that are new to <see cref="Kept"/>.</summary>
    /// <param name="newest">The number of the newest one.</param>
    /// <param name="isOn">Whether somebody still wants them.</param>
    public async Task KeepChangesAsync(long newest, Func<bool> isOn)
    {
        var after = Kept is [.., var last] ? last.Number : 0;
        if (newest <= after)
        {
            return;
        }

        await ReadChangesAsync(new ChangeQuery(after), page =>
        {
            if (!isOn())
            {
                return false;
            }

            Keep(page);

            // What comes after this is told by another state.
            return page[^1].Number < newest;
        }).ConfigureAwait(true);
    }

    /// <summary>Adds what the app tells by itself when it ends, or one of its windows.</summary>
    public void Add(LastPage page)
    {
        if (page is { Window: { } window, Frames: { } frames })
        {
            GetHistory(window).Add(frames);
        }

        if (page.Changes is { Count: > 0 } changes)
        {
            Keep(changes);
        }
    }

    private void Keep(IReadOnlyList<ChangeInfo> page)
    {
        var changes = page.Select(RecordingDraft.WithoutValues).ToList();
        if (Kept is [.., var last] && changes[0].Number <= last.Number)
        {
            // The last changes come with some that are there already, and the newest ones first.
            changes = [.. Join(Kept, changes)];
            Kept.Clear();
        }

        Kept.AddRange(changes);
        if (Kept.Count > RecordingFile.MaxEntries)
        {
            Kept.RemoveRange(0, Kept.Count - (RecordingFile.MaxEntries * 9 / 10));
        }
    }

    /// <summary>Reads what has led to a scene, from the app and from what was kept.</summary>
    /// <param name="window">Its window.</param>
    /// <param name="scene">Its number.</param>
    /// <param name="isOn">Whether somebody still wants it.</param>
    /// <exception cref="JsonRpcException">The app hangs or refuses. <see cref="GetKeptCauses"/> has what was kept.</exception>
    public async Task<FrameCauses> ReadCausesAsync(string window, long scene, Func<bool> isOn)
    {
        var changes = new List<ChangeInfo>();
        await ReadChangesAsync(new ChangeQuery(0, window, scene), page =>
        {
            changes.AddRange(page);
            return isOn();
        }).ConfigureAwait(true);

        // The app keeps only its last changes, so it can have forgotten some of them.
        return new FrameCauses(scene, Join(GetKeptCauses(window, scene).Changes, changes));
    }

    /// <summary>Gets what was kept of what has led to a scene.</summary>
    public FrameCauses GetKeptCauses(string window, long scene) => new(scene, FrameCauses.Select(Kept, window, scene));

    /// <summary>Reads what a recording would have now. What an app that has ended had told before is still there.</summary>
    /// <param name="windows">The windows that are open, or were at the end.</param>
    /// <param name="lastNodes">The visual tree that was read last. It is taken when the app does not tell its own any more.</param>
    /// <param name="isExpected">Whether an exception only says that the app is gone or hangs.</param>
    public async Task<RecordingDraft> CreateDraftAsync(Func<IReadOnlyList<WindowInfo>> windows, Func<IReadOnlyList<RecordedNode>> lastNodes, Func<Exception, bool> isExpected)
    {
        var changes = new List<ChangeInfo>();
        IReadOnlyList<string> messages = [];
        IReadOnlyList<RecordedNode>? nodes = null;
        var hasApp = false;
        try
        {
            if (CanAsk)
            {
                await ReadAllFramesAsync(windows()).ConfigureAwait(true);
                nodes = await ReadNodesAsync().ConfigureAwait(true);
                await ReadChangesAsync(new ChangeQuery(), page =>
                {
                    changes.AddRange(page);
                    return changes.Count < RecordingFile.MaxEntries;
                }).ConfigureAwait(true);
                messages = (await AskAsync(static (client, token) => client.GetMessagesAsync(token)).ConfigureAwait(true)).Lines;
                hasApp = true;
            }
        }
        catch (Exception exception) when (isExpected(exception))
        {
            // Without the app there is no text of it.
            (changes, messages) = ([], []);
        }

        var all = Join(Kept, changes);
        var histories = Histories.Where(static history => history.Frames.Count > 0).ToArray();
        return new RecordingDraft(
            new Recording(
                Recording.FormatName,
                Recording.NewestVersion,
                RecordingDraft.Cut(App.Name),
                windows(),
                [.. histories.Select(history => RecordingDraft.CreateFrames(history, RecordingFile.MaxEntries / histories.Length))],
                [.. all.Skip(all.Count - RecordingFile.MaxEntries)],
                [.. messages.Select(RecordingDraft.Cut)],
                nodes ?? lastNodes()),
            hasApp)
        { Run = this };
    }

    /// <summary>Reads the whole visual tree, without its names and its values.</summary>
    public async Task<IReadOnlyList<RecordedNode>> ReadNodesAsync()
        => [.. (await AskAsync(static (client, token) => client.ReadTreeAsync(new TreeQuery(IsVisual: true, MaxNodes: MostNodes), token)).ConfigureAwait(true)).Nodes.Select(RecordingDraft.CreateNode)];

    /// <summary>Reads changes, one page after the other.</summary>
    /// <param name="query">Which ones.</param>
    /// <param name="add">Gets each page, and says whether to go on.</param>
    public async Task ReadChangesAsync(ChangeQuery query, Func<IReadOnlyList<ChangeInfo>, bool> add)
    {
        for (var i = 0; i < MostPages; i++)
        {
            var page = await AskAsync((client, token) => client.GetChangesAsync(query, token)).ConfigureAwait(true);
            if (page.Changes.Count == 0 || !add(page.Changes) || !page.HasMore)
            {
                return;
            }

            query = query with { After = page.Changes[^1].Number };
        }
    }

    /// <summary>Joins changes that were kept and those that the app has just told, which know more.</summary>
    public static IReadOnlyList<ChangeInfo> Join(IReadOnlyList<ChangeInfo> kept, IReadOnlyList<ChangeInfo> told)
    {
        if (kept.Count == 0 || told.Count == 0)
        {
            return told.Count == 0 ? kept : told;
        }

        var numbers = told.Select(static change => change.Number).ToHashSet();
        return [.. kept.Where(change => !numbers.Contains(change.Number)).Concat(told).OrderBy(static change => change.Number)];
    }
}
