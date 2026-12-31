// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI;

/// <summary>
/// Watches whether a person could see what a window shows now, for a question that matters, such as "May this program read your files?".
/// <see cref="Window.WatchSeen"/> makes one.
/// </summary>
/// <remarks>
/// <code>
/// var seen = window.WatchSeen();
/// allow.Click(() => answer = seen.IsAnsweredByPerson(TimeSpan.FromSeconds(0.5)));
/// </code>
/// <para>
/// The time starts when the display has shown the content and nothing in it moves any more, and only counts while the window is active and not covered. It
/// starts again with another content: a text, a control, its place or its value. While a part that says something has no place in the window, is cut off
/// completely, has no opacity or lies below a window of a <see cref="Controls.WindowArea"/>, nobody can see the question. What is scrolled away does not count for this, because the user can scroll.
/// </para>
/// <para>
/// It does not notice a picture that has no name, what the application draws over the question, a color that nobody can read, and a part of a text
/// that is cut off. The content is compared before each answer, so an event that changes the question and also answers it counts for the question before.
/// </para>
/// </remarks>
public sealed class SeenWatch : IDisposable
{
    // What each window system would have to tell.
    private const PlatformFeatures Needed = PlatformFeatures.FrameShown | PlatformFeatures.Covered;

    private readonly Window _window;
    private List<SeenPart> _content = [];
    private bool _canBeSeen;

    // The first scene with this content, and when each window has shown it: this one and those of its popups.
    private long _scene;
    private readonly List<(WindowView View, TimeSpan? Time)> _shown = [];

    // Since when the user works with the window and nothing covers it.
    private TimeSpan? _attentiveSince;

    internal SeenWatch(Window window) => _window = window;

    // The window of the system gets the events.
    private TimeSpan? ActedAt => (_window.SystemWindow ?? _window).PersonActedAt;

    /// <summary>
    /// Gets what the window system cannot tell: <see cref="PlatformFeatures.FrameShown"/>, <see cref="PlatformFeatures.Covered"/>, both or
    /// <see cref="PlatformFeatures.None"/>. Without the first one, the time starts when the window system has got the content. Without the second one, another
    /// window can lie over the question. An app that needs to be sure asks in another way then.
    /// </summary>
    /// <exception cref="InvalidOperationException">The window is not open.</exception>
    public PlatformFeatures MissingFeatures
        => Needed & ~(_window.Application ?? throw new InvalidOperationException($"{_window} is not open.")).Features;

    /// <summary>
    /// Gets how long a person could see what the window shows now, or zero when nobody can. While an event of the user is handled, it is the time until
    /// this event.
    /// </summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public TimeSpan SeenTime
    {
        get
        {
            _window.VerifyAccess();
            if (_window.Application is not { } application || GetShownTime() is not { } shown || _attentiveSince is not { } attentive)
            {
                return TimeSpan.Zero;
            }

            var time = ActedAt ?? ApplicationInfo.GetTime(application.TimeProvider);
            var start = shown > attentive ? shown : attentive;
            return time > start ? time - start : TimeSpan.Zero;
        }
    }

    /// <summary>
    /// Gets whether a person answers at this moment, and could see the question before. Call it in the handler of the answer, before an <c>await</c> and before
    /// the window closes. It is <see langword="false"/> for an agent and for code that presses the button, also when the code does so because of something else
    /// that the person has done. Keys and clicks of a test count as those of a person.
    /// </summary>
    /// <param name="minimumTime">How long the person must have seen it, such as half a second. This is also against a click that was meant for something else.</param>
    /// <returns>Whether the answer counts.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="minimumTime"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool IsAnsweredByPerson(TimeSpan minimumTime)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minimumTime, TimeSpan.Zero);
        return SeenTime is var time && time > TimeSpan.Zero && time >= minimumTime && ActedAt is not null;
    }

    /// <summary>Ends the watch. After it nobody can see the question.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Dispose()
    {
        _window.VerifyAccess();
        _window.EndWatch(this);
        Reset();
    }

    /// <summary>The window has closed, or can no longer say what it shows.</summary>
    internal void Reset()
    {
        LeaveContent();
        _attentiveSince = null;
    }

    /// <summary>What the window shows is no longer what it says.</summary>
    internal void LeaveContent()
    {
        (_content, _scene) = ([], 0);
        _shown.Clear();
    }

    /// <summary>Gets whether this is still what the user could see. Without any content there is nothing to compare.</summary>
    internal bool IsContent(List<SeenPart> content, bool canBeSeen) => _scene == 0 || (_canBeSeen == canBeSeen && _content.SequenceEqual(content));

    /// <summary>The window thread gets a new scene.</summary>
    /// <param name="scene">Its number.</param>
    /// <param name="content">What it says.</param>
    /// <param name="canBeSeen">Whether something of each part is in a window.</param>
    /// <param name="view">The window. Those of the popups are in the content.</param>
    /// <returns>Whether it has another content, so that somebody has to say when it is seen.</returns>
    internal bool OnScene(long scene, List<SeenPart> content, bool canBeSeen, WindowView view)
    {
        if (_scene != 0 && IsContent(content, canBeSeen))
        {
            return false;
        }

        (_content, _scene, _canBeSeen) = (content, scene, canBeSeen);
        _shown.Clear();
        _shown.Add((view, null));
        foreach (var part in content)
        {
            if (part.View is { } popup)
            {
                _shown.Add((popup, null));
            }
        }

        return true;
    }

    /// <summary>A window has shown a scene for the first time, or nobody can see it any more. Then the scene is 0.</summary>
    internal void OnSeen(WindowView view, long scene, TimeSpan time)
    {
        for (var i = 0; i < _shown.Count; i++)
        {
            if (ReferenceEquals(_shown[i].View, view) && (scene == 0 || scene >= _scene))
            {
                _shown[i] = (view, scene == 0 ? null : _shown[i].Time ?? time);
            }
        }
    }

    internal void OnAttention(bool isAttentive, TimeSpan now) => _attentiveSince = isAttentive ? _attentiveSince ?? now : null;

    /// <summary>Gets when the last one of the windows has shown the content, or <see langword="null"/> while one has not.</summary>
    private TimeSpan? GetShownTime()
    {
        if (!_canBeSeen || _shown.Count == 0)
        {
            return null;
        }

        var last = TimeSpan.MinValue;
        foreach (var (_, time) in _shown)
        {
            if (time is not { } shown)
            {
                return null;
            }

            last = shown > last ? shown : last;
        }

        return last;
    }
}
