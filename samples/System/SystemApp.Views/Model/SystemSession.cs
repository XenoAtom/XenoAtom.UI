// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace SystemApp.Model;

/// <summary>What the app knows of a computer. It measures again and again, but only while somebody looks. All of it belongs to the UI thread.</summary>
public sealed class SystemSession : IDisposable
{
    private readonly TimeProvider _time;
    private readonly CancellationTokenSource _end = new();
    private readonly Dictionary<EntryKey, Entry> _byKey = [];
    private readonly HashSet<EntryKey> _seen = [];

    // A service that comes back is the same one for whoever looks at it. A process never does.
    private readonly Dictionary<EntryKey, Entry> _gone = [];
    private readonly List<Entry> _new = [];
    private readonly State<SystemSnapshot?> _snapshot = new(null);
    private readonly State<DateTimeOffset?> _lostSince = new(null);
    private readonly State<int> _errorCount = new(0);
    private TaskCompletionSource? _wakes;
    private bool _isWatched;

    /// <summary>Initializes a new instance of the <see cref="SystemSession"/> class.</summary>
    /// <param name="source">The computer.</param>
    /// <param name="time">The clock.</param>
    public SystemSession(ISystemSource source, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(time);
        (Source, _time) = (source, time);
        var count = Math.Max(2, (int)(TimeSpan.FromMinutes(1) / source.Interval));
        Loads = new LiveHistory(source.Interval, count, time);
        Memory = new LiveHistory(source.Interval, count, time);
        Log = new LogDocument(time);
    }

    /// <summary>Gets the computer.</summary>
    public ISystemSource Source { get; }

    /// <summary>Gets the processes or services.</summary>
    public BindableList<Entry> Entries { get; } = [];

    /// <summary>Gets the newest snapshot, or <see langword="null"/> before the first one.</summary>
    public SystemSnapshot? Snapshot => _snapshot.Value;

    /// <summary>Gets the load of the computer over the last minute.</summary>
    public LiveHistory Loads { get; }

    /// <summary>Gets the memory in use over the last minute, in GiB.</summary>
    public LiveHistory Memory { get; }

    /// <summary>Gets what has happened: what began and ended, and what the user did.</summary>
    public LogDocument Log { get; }

    /// <summary>Gets since when the computer does not answer, or <see langword="null"/>. The values are those of this moment.</summary>
    public DateTimeOffset? LostSince => _lostSince.Value;

    /// <summary>Gets how many errors are in <see cref="Log"/> since the start.</summary>
    public int ErrorCount => _errorCount.Value;

    /// <summary>Called after each line of <see cref="Log"/>.</summary>
    public event Action? Reported;

    /// <summary>Called after each snapshot.</summary>
    public event Action? Updated;

    /// <summary>Gets or sets whether somebody can see the values. Otherwise nothing is measured, and no timer runs.</summary>
    public bool IsWatched
    {
        get => _isWatched;
        set
        {
            _isWatched = value;
            if (value)
            {
                _wakes?.TrySetResult();
            }
        }
    }

    /// <summary>Measures until the session ends.</summary>
    /// <returns>A task that ends with the session.</returns>
    public async Task RunAsync()
    {
        while (!_end.IsCancellationRequested)
        {
            if (!_isWatched)
            {
                _wakes = new TaskCompletionSource();
                await _wakes.Task;
                _wakes = null;
                continue;
            }

            try
            {
                Apply(await Source.ReadAsync(_end.Token));
                await Task.Delay(Source.Interval, _time, _end.Token);
            }
            catch (IOException exception)
            {
                Lose(exception);
                await WaitAsync();
            }
            catch (OperationCanceledException) when (_end.IsCancellationRequested)
            {
            }
        }
    }

    /// <summary>Finds an entry that is still there.</summary>
    /// <param name="key">What stays the same.</param>
    /// <returns>The entry, or <see langword="null"/>.</returns>
    public Entry? Find(EntryKey key) => _byKey.GetValueOrDefault(key);

    /// <summary>Does something with the run that the user has seen, and writes it into the log.</summary>
    /// <param name="entry">The process or the service.</param>
    /// <param name="run">The run that the user has seen when somebody asked.</param>
    /// <param name="action">One action.</param>
    /// <returns>What came of it.</returns>
    public async Task<ActionResult?> ActAsync(Entry entry, RunKey? run, EntryActions action)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var what = action switch { EntryActions.Start => "Start", EntryActions.Stop => "End", _ => "End at once" };
        try
        {
            var result = await Source.ActAsync(entry.Key, run, action, _end.Token);
            Write(entry, result == ActionResult.Done ? LogSeverity.Info : LogSeverity.Warning, $"{what}: {GetText(result)}");
            return result;
        }
        catch (IOException exception)
        {
            Write(entry, LogSeverity.Error, $"{what}: {exception.Message}");
            Lose(exception);
            return null;
        }
        catch (OperationCanceledException) when (_end.IsCancellationRequested)
        {
            // The window has closed meanwhile.
            return null;
        }
    }

    /// <summary>Gets what came of an action in words.</summary>
    /// <param name="result">What came of it.</param>
    /// <returns>A sentence.</returns>
    public static string GetText(ActionResult result) => result switch
    {
        ActionResult.Done => "The system has taken it.",
        ActionResult.Gone => "It has ended already.",
        ActionResult.Replaced => "Its number belongs to another program now, which was left alone.",
        ActionResult.Refused => "You may not do this.",
        _ => "It has no window that could be closed. End it at once instead.",
    };

    /// <inheritdoc/>
    public void Dispose()
    {
        _end.Cancel();
        _wakes?.TrySetResult();
    }

    private async Task WaitAsync()
    {
        try
        {
            await Task.Delay(Source.Interval, _time, _end.Token);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void Lose(IOException exception)
    {
        if (_lostSince.Peek() is null)
        {
            _lostSince.Value = _time.GetLocalNow();
            Report(LogSeverity.Error, Source.Name, $"No answer: {exception.Message}");
        }
    }

    private void Apply(SystemSnapshot snapshot)
    {
        if (_lostSince.Peek() is not null)
        {
            _lostSince.Value = null;
            Report(LogSeverity.Info, Source.Name, "It answers again.");
        }

        var (isFirst, now) = (_snapshot.Peek() is null, _time.GetLocalNow());
        _seen.Clear();
        foreach (var sample in snapshot.Entries)
        {
            // A key that comes twice is one entry.
            if (!_seen.Add(sample.Key))
            {
                continue;
            }

            if (_byKey.TryGetValue(sample.Key, out var entry))
            {
                Tell(entry, entry.Peek(), sample);
            }
            else
            {
                if (_gone.Remove(sample.Key, out entry))
                {
                    entry.Return();
                }
                else
                {
                    entry = new Entry(sample, Source.Interval, _time);
                }

                _byKey.Add(sample.Key, entry);
                _new.Add(entry);
                if (!isFirst)
                {
                    Write(entry, LogSeverity.Info, "Began");
                }
            }

            entry.Set(sample, now);
        }

        for (var i = Entries.Count - 1; i >= 0; i--)
        {
            var entry = Entries[i];
            if (!_seen.Contains(entry.Key))
            {
                entry.End(now);
                Write(entry, LogSeverity.Info, "Ended");
                _byKey.Remove(entry.Key);
                if (entry.Key.Service is not null)
                {
                    _gone.Add(entry.Key, entry);
                }

                Entries.RemoveAt(i);
            }
        }

        Entries.AddRange(_new);
        _new.Clear();
        foreach (var message in snapshot.Messages)
        {
            if (Find(message.Key) is { } entry)
            {
                Write(entry, message.Severity, message.Text);
            }
        }

        _snapshot.Value = snapshot;
        Loads.Add(snapshot.Load);
        Memory.Add(snapshot.MemoryUsed / (double)(1L << 30));
        Updated?.Invoke();
    }

    private void Tell(Entry entry, EntrySample before, EntrySample now)
    {
        if (before.State != now.State)
        {
            Write(entry, now.State == EntryState.Failed ? LogSeverity.Error : LogSeverity.Info, now.State.ToString());
        }
    }

    private void Write(Entry entry, LogSeverity severity, string text)
    {
        entry.Log.Add(severity, text);
        Report(severity, entry.Peek().Name, text);
    }

    private void Report(LogSeverity severity, string source, string text)
    {
        Log.Add(severity, source, text);
        if (severity >= LogSeverity.Error)
        {
            _errorCount.Value = _errorCount.Peek() + 1;
        }

        Reported?.Invoke();
    }
}
