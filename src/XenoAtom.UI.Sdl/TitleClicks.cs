// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl;

/// <summary>
/// Finds double clicks on a title with X11. There the system takes the pointer when the user presses the title, to move the window, and SDL never tells that
/// the button was released. But the pointer comes back then, and SDL asks again what is at its place. With Wayland SDL does not even tell the press.
/// </summary>
internal struct TitleClicks
{
    // How long after a press a second one makes both a double click, and how far it can be away, in the coordinates of SDL.
    private static readonly TimeSpan s_longest = TimeSpan.FromMilliseconds(500);
    private const int Distance = 4;

    private (TimeSpan Time, SDL.Point Point)? _first;
    private SDL.Point? _second;

    /// <summary>Gets whether the user has pressed, and the pointer has not come back yet.</summary>
    public bool IsHeld { get; private set; }

    /// <summary>The user has pressed where the system moves or resizes the window.</summary>
    /// <param name="time">When it came.</param>
    /// <param name="point">Where it is.</param>
    /// <param name="isOnTitle">Whether it is on the title. A press somewhere else ends a pair.</param>
    /// <returns>Whether it is a new press. SDL tells one twice on X11 when the window manager looks at it first.</returns>
    public bool Press(TimeSpan time, SDL.Point point, bool isOnTitle)
    {
        if (IsHeld)
        {
            return false;
        }

        IsHeld = true;
        var isSecond = isOnTitle && _first is var (last, place) && time - last <= s_longest && IsNear(point, place);
        _second = isSecond ? point : null;
        _first = isOnTitle && !isSecond ? (time, point) : null;
        return true;
    }

    /// <summary>The pointer has come back to the window.</summary>
    /// <param name="point">Where it is now.</param>
    /// <returns>Whether this is the end of a double click. Before, the window manager would give the window its old size again at the end of the move.</returns>
    public bool Release(SDL.Point point)
    {
        var isDoubleClick = IsHeld && _second is { } second && IsNear(point, second);
        if (_first is { } first && !IsNear(point, first.Point))
        {
            // The user has moved the window.
            _first = null;
        }

        (IsHeld, _second) = (false, null);
        return isDoubleClick;
    }

    private static bool IsNear(SDL.Point a, SDL.Point b) => Math.Abs(a.X - b.X) <= Distance && Math.Abs(a.Y - b.Y) <= Distance;
}
