// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Model;

/// <summary>
/// One run of an app, or one recording, and what was read of it. This stays after the end of the connection. Each app that somebody chooses gets a new one, so nothing
/// of the one before can come into it.
/// </summary>
internal sealed class AppRun
{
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
        var answer = await ask(Client ?? throw new IOException("There is no connection to the app."), Token);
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
            page = await AskAsync((client, token) => client.GetFramesAsync(history.Next, token));
            history.Add(page);
        }
        while (page.HasMore);
    }

    /// <summary>Reads changes, one page after the other.</summary>
    /// <param name="query">Which ones.</param>
    /// <param name="add">Gets each page, and says whether to go on.</param>
    public async Task ReadChangesAsync(ChangeQuery query, Func<IReadOnlyList<ChangeInfo>, bool> add)
    {
        for (var i = 0; i < MostPages; i++)
        {
            var page = await AskAsync((client, token) => client.GetChangesAsync(query, token));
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
