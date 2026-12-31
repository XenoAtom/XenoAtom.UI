// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using XenoAtom.Drawing;
using XenoAtom.JsonRpc;

namespace XenoAtom.UI.Mcp.Server;

/// <summary>
/// Takes a picture of a window each time that something has changed, with the pointers of the agents, and makes one animated picture of them. While nothing changes it asks for nothing.
/// </summary>
internal sealed class Film
{
    /// <summary>The largest number of bytes of the file, about what a pull request takes.</summary>
    public const long MaxBytes = 10_000_000;

    /// <summary>How long a picture is there at most. An agent thinks between two calls, and nobody wants to watch this.</summary>
    public static readonly TimeSpan LongestStill = TimeSpan.FromSeconds(1);

    /// <summary>How long the animated picture gets at most.</summary>
    public static readonly TimeSpan MaxTime = TimeSpan.FromSeconds(60);

    private static readonly TimeSpan s_timeBetween = TimeSpan.FromMilliseconds(40);

    private readonly CancellationTokenSource _end = new();
    private readonly SemaphoreSlim _changed = new(1, 1);
    private readonly IInspectedApp _app;
    private readonly CaptureRequest _request;
    private readonly Lock _lock = new();
    private Task _running = Task.CompletedTask;
    private AnimatedPng? _pictures;
    private Bitmap? _last;
    private long _lastTime;
    private string? _reason;
    private Task<AnimatedPng>? _finished;
    private volatile bool _isDeaf;

    private Film(InspectedAppEntry entry, IInspectedApp app, CaptureRequest request) => (Entry, _app, _request) = (entry, app, request);

    /// <summary>Gets the app.</summary>
    public InspectedAppEntry Entry { get; }

    /// <summary>Gets why no more pictures are taken, as a sentence, or <see langword="null"/>.</summary>
    public string? End
    {
        get
        {
            lock (_lock)
            {
                return _reason;
            }
        }
    }

    /// <summary>Takes the first picture, and goes on until <see cref="FinishAsync"/> or a limit.</summary>
    public static async Task<Film> StartAsync(InspectedAppEntry entry, IInspectedApp app, CaptureRequest request, CancellationToken cancellationToken)
    {
        var film = new Film(entry, app, request);
        await film.TakeAsync(cancellationToken).ConfigureAwait(false);
        film._running = Task.Run(film.RunAsync, CancellationToken.None);
        return film;
    }

    /// <summary>Takes the last picture and ends. Another call gets the same pictures.</summary>
    /// <returns>All pictures.</returns>
    public Task<AnimatedPng> FinishAsync()
    {
        lock (_lock)
        {
            return _finished ??= Task.Run(FinishOnceAsync);
        }
    }

    private async Task<AnimatedPng> FinishOnceAsync()
    {
        await StopAsync().ConfigureAwait(false);
        if (End is null)
        {
            try
            {
                await TakeAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is JsonRpcException or IOException)
            {
                // The app has ended. The pictures until then are there.
            }
        }

        if (_last is not null)
        {
            // It stays for a moment before all begins again.
            AddLast(LongestStill);
            _last = null;
        }

        return _pictures!;
    }

    /// <summary>Ends without a picture.</summary>
    public async Task StopAsync()
    {
        await _end.CancelAsync().ConfigureAwait(false);
        await _running.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    private async Task RunAsync()
    {
        var watching = WatchAsync();
        try
        {
            while (true)
            {
                await _changed.WaitAsync(_end.Token).ConfigureAwait(false);
                await TakeAsync(_end.Token).ConfigureAwait(false);
                if (End is not null)
                {
                    return;
                }

                if (_isDeaf)
                {
                    Tell("It has ended by itself: the app does not tell of its changes any more.");
                    return;
                }

                var rest = s_timeBetween - Stopwatch.GetElapsedTime(_lastTime);
                if (rest > TimeSpan.Zero)
                {
                    await Task.Delay(rest, _end.Token).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (_end.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is JsonRpcException or IOException or OperationCanceledException or InvalidDataException)
        {
            Tell($"No more pictures could be taken: {exception.Message}");
        }
        finally
        {
            await _end.CancelAsync().ConfigureAwait(false);
            await watching.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private async Task WatchAsync()
    {
        try
        {
            await foreach (var state in _app.WatchAsync(new WatchRequest(HasFrames: true, IsLive: true), _end.Token).ConfigureAwait(false))
            {
                if (state.Last is { IsEnd: true })
                {
                    break;
                }

                Hurry();
            }
        }
        finally
        {
            // The next picture says what is wrong with the app, or is the last one.
            _isDeaf = true;
            Hurry();
        }

        void Hurry()
        {
            if (_changed.CurrentCount == 0)
            {
                _changed.Release();
            }
        }
    }

    private async Task TakeAsync(CancellationToken cancellationToken)
    {
        var (data, _) = await _app.ReadPictureAsync(_request, cancellationToken).ConfigureAwait(false);
        var now = Stopwatch.GetTimestamp();
        var picture = Bitmap.Decode(data);
        if (_last is not null)
        {
            AddLast(Stopwatch.GetElapsedTime(_lastTime, now));
        }

        _pictures ??= new AnimatedPng(picture.Size, MaxBytes);
        (_last, _lastTime) = (End is null ? picture : null, now);
    }

    /// <summary>Adds the last picture. When the film is full, this ends it.</summary>
    private void AddLast(TimeSpan time)
    {
        var rest = MaxTime - _pictures!.Duration;
        time = time < LongestStill ? time : LongestStill;
        if (!_pictures.Add(_last!, time < rest ? time : rest) || time >= rest)
        {
            Tell(string.Create(CultureInfo.InvariantCulture, $"It has ended by itself: a film has at most {MaxTime.TotalSeconds} seconds and {MaxBytes / 1_000_000} MB."));
        }
    }

    private void Tell(string reason)
    {
        lock (_lock)
        {
            _reason ??= reason;
        }
    }
}
