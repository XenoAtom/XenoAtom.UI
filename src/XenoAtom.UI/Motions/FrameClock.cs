// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI;

/// <summary>
/// Asks a window for frames while something reads <see cref="Clock.Seconds"/>. When nobody has read it since the last frame, nobody asks for the next. What is read for a visual that is
/// scrolled away sleeps until somebody can see it.
/// </summary>
internal sealed class FrameClock(Application application)
{
    // Those that wait for the next one that reads, such as a row that comes into view.
    private const int MostFree = 32;

    private static readonly Predicate<Run> s_isSeen = static run => run is not IVisualRun one || one.Visual.CanBeSeen();
    private static readonly Predicate<Run> s_isThere = static run => run is not IVisualRun one || one.Visual.SystemWindow is not null;

    private readonly TimeSpan _start = ApplicationInfo.GetTime(application.TimeProvider);
    private readonly State<double> _seconds = new(0);

    // Who has read the time, a visual or a run. Each one is woken alone.
    private readonly Dictionary<object, Reader> _readers = [];
    private readonly Stack<Reader> _free = [];
    private int _missing;

    // Whether something wants the time without a reader of its own.
    private bool _isWanted;

    // The one that was asked, until it answers.
    private WindowView? _asked;

    public double Read()
    {
        // The setting is a dependency too, so everything goes on when the user wants motion again.
        if (Run.Current is not { } run || application.TracksReducedMotion)
        {
            return _seconds.Value;
        }

        // The function of a property is a computed value. It does not know the visual, but the clock can ask who needs it.
        var who = (run as IVisualRun)?.Visual ?? (object)run;
        if (!_readers.TryGetValue(who, out var reader))
        {
            if (!_free.TryPop(out reader))
            {
                // A run does not hear of a value that it has made itself, so it gets one after this turn. The next frame is for it in any case.
                (_isWanted, _missing) = (true, _missing + 1);
                return _seconds.Value;
            }

            _readers.Add(who, reader);
        }

        reader.IsWanted = true;
        _ = reader.Ticks.Value;
        return _seconds.Peek();
    }

    /// <summary>Lets the current run go again in the next frame, also when the user wants less motion: for what follows a scroll of the hand.</summary>
    public void Follow()
    {
        _isWanted = true;
        _ = _seconds.Value;
    }

    /// <summary>Asks for one <see cref="Tick"/> with the next frame, when a window can show one.</summary>
    public void AskForTick()
    {
        _isWanted = true;
        Update();
    }

    /// <summary>Called at the end of a turn.</summary>
    public void Update()
    {
        for (; _missing > 0; _missing--)
        {
            _free.Push(new Reader());
        }

        if ((_asked is { Window: { IsHidden: false } window } asked && ReferenceEquals(window.View, asked)) || !IsWanted())
        {
            return;
        }

        _asked = null;
        for (var i = 0; i < application.SystemWindows.Count; i++)
        {
            if (application.SystemWindows[i] is { IsHidden: false, View: { } view })
            {
                _asked = view;
                view.RequestTick();
                break;
            }
        }
    }

    /// <summary>It is time for the next frame.</summary>
    public void Tick(TimeSpan time)
    {
        _asked = null;
        var seconds = Math.Max(_seconds.Value, (time - _start).TotalSeconds);
        if (seconds == _seconds.Value)
        {
            // Nobody hears of it, and somebody asks again.
            return;
        }

        _isWanted = false;
        _seconds.Value = seconds;
        foreach (var (who, reader) in _readers)
        {
            if (!reader.IsWanted)
            {
                // It was woken for the last frame, and has not asked again.
                Forget(who, reader);
            }
            else if (Matches(who, s_isSeen))
            {
                reader.IsWanted = false;
                reader.Ticks.Value++;
            }
        }
    }

    private bool IsWanted()
    {
        var isWanted = _isWanted;
        foreach (var (who, reader) in _readers)
        {
            if (!Matches(who, s_isThere))
            {
                // Without a tick, nobody else lets go of it.
                Forget(who, reader);
            }
            else
            {
                isWanted = isWanted || (reader.IsWanted && Matches(who, s_isSeen));
            }
        }

        return isWanted;
    }

    private void Forget(object who, Reader reader)
    {
        // A computed value that somebody reads later has to ask for the time again.
        reader.Ticks.Value++;
        _readers.Remove(who);
        if (_free.Count < MostFree)
        {
            _free.Push(reader);
        }
    }

    private static bool Matches(object who, Predicate<Run> match)
        => who is Visual visual ? (match == s_isSeen ? visual.CanBeSeen() : visual.SystemWindow is not null) : ((Run)who).IsNeededBy(match);

    private sealed class Reader
    {
        public State<int> Ticks { get; } = new(0);

        // Whether it has read the time since the last tick.
        public bool IsWanted { get; set; }
    }
}
