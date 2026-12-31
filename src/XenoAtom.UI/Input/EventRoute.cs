// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;

namespace XenoAtom.UI.Input;

/// <summary>The visuals that hear of an event, as they are when it begins: a handler can change the tree meanwhile.</summary>
internal readonly ref struct EventRoute
{
    private readonly Visual[] _visuals;
    private readonly Window? _window;

    // The window to which a key goes on.
    private readonly Window? _around;

    /// <summary>Finds the way from a visual to the outside.</summary>
    /// <param name="source">The visual where it happens.</param>
    /// <param name="isKey">
    /// Whether it goes from a popup to the visual to which the popup belongs, as a key does. The pointer is not over that one.
    /// </param>
    public EventRoute(Visual source, bool isKey = false)
    {
        _window = source.SystemWindow;
        _around = isKey ? _window?.PlaceOfKeys?.SystemWindow : null;
        for (var visual = source; visual is not null; visual = GetNext(visual, isKey))
        {
            Count++;
            if (OwnCount == 0 && visual is Layer)
            {
                OwnCount = Count;
            }
        }

        OwnCount = OwnCount == 0 ? Count : OwnCount;

        _visuals = ArrayPool<Visual>.Shared.Rent(Count);
        var index = 0;
        for (var visual = source; visual is not null; visual = GetNext(visual, isKey))
        {
            _visuals[index++] = visual;
        }
    }

    public int Count { get; }

    /// <summary>Gets how many of them are in the popup of the source, or all when it is in none. The rest is what the popup belongs to.</summary>
    public int OwnCount { get; }

    /// <summary>Gets a visual, or <see langword="null"/> when it has left the window meanwhile. The source is the first one.</summary>
    public Visual? this[int index] => _visuals[index] is { IsLeaving: false } visual && IsStillThere(visual.SystemWindow) ? visual : null;

    public void Dispose()
    {
        _visuals.AsSpan(0, Count).Clear();
        ArrayPool<Visual>.Shared.Return(_visuals);
    }

    // A visual that is in no window hears of its own events too.
    private bool IsStillThere(Window? window) => ReferenceEquals(window, _window) || (window is not null && ReferenceEquals(window, _around));

    // What is behind a dialog or a menu hears of no key.
    private static Visual? GetNext(Visual visual, bool isKey)
        => !isKey ? visual.ShowsWindow ? null : visual.PlaceParent
            : visual is Layer { IsModal: true } or Layer { KeepsKeys: true } or Window { IsModal: true } ? null
            : visual is Window { PlaceOfKeys: { } place } ? place : visual.Parent;
}
