// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Mcp;

namespace Videos.Driving;

/// <summary>What a scenario has while it plays: the hands that use the window, and the transcript.</summary>
internal sealed class Stage : IAsyncDisposable
{
    private readonly SampleApp _app;
    private readonly CancellationToken _cancellationToken;
    private readonly List<JsonRpcConnection> _hands = [];
    private readonly List<TranscriptLine> _transcript = [];
    private long? _start;

    private Stage(SampleApp app, CancellationToken cancellationToken)
    {
        (_app, _cancellationToken) = (app, cancellationToken);
        Setup = new Hand(app.Client, app.Window, cancellationToken);
    }

    /// <summary>Gets the hand of the person. Its pointer is in the video after its first gesture.</summary>
    public Hand Hand { get; private set; } = null!;

    /// <summary>Gets a hand without a pointer, which prepares the app and changes what no hand could.</summary>
    public Hand Setup { get; }

    /// <summary>Gets what was said until now.</summary>
    public IReadOnlyList<TranscriptLine> Transcript => _transcript;

    /// <summary>Gets what runs after each line of the transcript, or <see langword="null"/>.</summary>
    public Func<TranscriptLine, Task>? OnSaid { get; set; }

    public static async Task<Stage> CreateAsync(SampleApp app, CancellationToken cancellationToken)
    {
        var stage = new Stage(app, cancellationToken);
        stage.Hand = await stage.AddHandAsync("You");
        return stage;
    }

    /// <summary>Starts the clock of the transcript, when the recording has started.</summary>
    public void Begin() => _start = Stopwatch.GetTimestamp();

    /// <summary>Writes a line into the transcript, with the time of now: what the video shows from here on.</summary>
    public async Task SayAsync(string text)
    {
        var line = new TranscriptLine(_start is { } start ? Stopwatch.GetElapsedTime(start) : TimeSpan.Zero, text);
        _transcript.Add(line);
        if (OnSaid is { } onSaid)
        {
            await onSaid(line);
        }
    }

    /// <summary>Gives the window another hand, whose pointer has its own name and color, such as that of an agent.</summary>
    public async Task<Hand> AddHandAsync(string name)
    {
        var connection = await _app.ConnectAsync(name, _cancellationToken);
        _hands.Add(connection);
        return new Hand(connection.GetClient<IInspectedApp>(), _app.Window, _cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var hand in _hands)
        {
            await hand.DisposeAsync();
        }
    }
}

/// <summary>A line of a transcript.</summary>
/// <param name="Time">The time in the video.</param>
/// <param name="Text">What it shows from then on.</param>
internal sealed record TranscriptLine(TimeSpan Time, string Text);
