// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;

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
/// The time starts when the display has shown the content, and only counts while the window is active and not covered. It starts again with another
/// content: a text, a control, its place or its value. A picture without a name is not noticed, and neither is a focus or a button that goes down.
/// </remarks>
public sealed class SeenWatch : IDisposable
{
    // What each window system would have to tell.
    private const PlatformFeatures Needed = PlatformFeatures.FrameShown | PlatformFeatures.Covered;

    // The user changes these while they answer.
    private const SemanticStates Ignored = SemanticStates.Focused | SemanticStates.Pressed;

    private readonly Window _window;
    private ImmutableArray<UINode> _content = [];

    // The first scene with this content, and when it was seen.
    private long _scene;
    private TimeSpan? _shownAt;

    // Since when the user works with the window and nothing covers it.
    private TimeSpan? _attentiveSince;

    internal SeenWatch(Window window) => _window = window;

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
            if (_window.Application is not { } application || _shownAt is not { } shown || _attentiveSince is not { } attentive)
            {
                return TimeSpan.Zero;
            }

            var time = _window.PersonActedAt ?? ApplicationInfo.GetTime(application.TimeProvider);
            var start = shown > attentive ? shown : attentive;
            return time > start ? time - start : TimeSpan.Zero;
        }
    }

    /// <summary>
    /// Gets whether a person answers at this moment, and could see the question before. Call it in the handler of the answer, before an <c>await</c> and before
    /// the window closes. It is <see langword="false"/> for a test, an agent and code that presses the button.
    /// </summary>
    /// <param name="minimumTime">How long the person must have seen it, such as half a second. This is also against a click that was meant for something else.</param>
    /// <returns>Whether the answer counts.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="minimumTime"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool IsAnsweredByPerson(TimeSpan minimumTime)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minimumTime, TimeSpan.Zero);
        return SeenTime is var time && time > TimeSpan.Zero && time >= minimumTime && _window.PersonActedAt is not null;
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
    internal void Reset() => (_content, _scene, _shownAt, _attentiveSince) = ([], 0, null, null);

    /// <summary>The window thread gets a new scene.</summary>
    /// <returns>Whether it has another content, so that somebody has to say when it is seen.</returns>
    internal bool OnScene(long scene, ImmutableArray<UINode> content)
    {
        if (_scene != 0 && AreSame(_content, content))
        {
            return false;
        }

        (_content, _scene, _shownAt) = (content, scene, null);
        return true;
    }

    /// <summary>A scene was seen for the first time.</summary>
    internal void OnSeen(long scene, TimeSpan time)
    {
        if (_scene != 0 && scene >= _scene)
        {
            _shownAt ??= time;
        }
    }

    internal void OnAttention(bool isAttentive, TimeSpan now) => _attentiveSince = isAttentive ? _attentiveSince ?? now : null;

    private static bool AreSame(ImmutableArray<UINode> first, ImmutableArray<UINode> second)
    {
        if (first.Length != second.Length)
        {
            return false;
        }

        for (var i = 0; i < first.Length; i++)
        {
            if (first[i] with { States = first[i].States & ~Ignored } != second[i] with { States = second[i].States & ~Ignored })
            {
                return false;
            }
        }

        return true;
    }
}
