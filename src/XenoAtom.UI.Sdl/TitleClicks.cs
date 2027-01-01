// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// Finds double clicks on a title with X11 and Wayland. There the system takes the pointer when the user presses the title, to move the window, and nobody tells that
/// the button was released. But the pointer comes back then, and SDL asks again what is at its place.
/// </summary>
internal struct TitleClicks
{
    // How long after a press a second one makes both a double click, and how far it can be away, in the coordinates of SDL.
    private static readonly TimeSpan s_longest = TimeSpan.FromMilliseconds(500);
    private const int Distance = 4;

    // The user moves the window with a second press that lasts longer. With Wayland nobody tells that a window has moved.
    private static readonly TimeSpan s_longestHold = TimeSpan.FromMilliseconds(300);

    private (TimeSpan Time, SDL_Point Point, int Seat)? _first;
    private (TimeSpan Time, SDL_Point Point)? _second;

    /// <summary>Gets whether the user has pressed, and the pointer has not come back yet.</summary>
    public bool IsHeld { get; private set; }

    /// <summary>The user has pressed where the system moves or resizes the window.</summary>
    /// <param name="time">When it came.</param>
    /// <param name="point">Where it is.</param>
    /// <param name="isOnTitle">Whether it is on the title. A press somewhere else ends a pair.</param>
    /// <param name="seat">Which pointer it is, when there are several.</param>
    /// <returns>Whether it is a new press. SDL tells one twice on X11 when the window manager looks at it first.</returns>
    public bool Press(TimeSpan time, SDL_Point point, bool isOnTitle, int seat)
    {
        if (IsHeld)
        {
            return false;
        }

        IsHeld = true;
        var isSecond = isOnTitle && _first is { } first && first.Seat == seat && time - first.Time <= s_longest && IsNear(point, first.Point);
        _second = isSecond ? (time, point) : null;
        _first = isOnTitle && !isSecond ? (time, point, seat) : null;
        return true;
    }

    /// <summary>The pointer has come back to the window.</summary>
    /// <param name="time">When it came.</param>
    /// <param name="point">Where it is now.</param>
    /// <returns>Whether this is the end of a double click. Before, the window manager would give the window its old size again at the end of the move.</returns>
    public bool Release(TimeSpan time, SDL_Point point)
    {
        var isDoubleClick = IsHeld && _second is { } second && time - second.Time <= s_longestHold && IsNear(point, second.Point);
        if (_first is { } first && !IsNear(point, first.Point))
        {
            // The user has moved the window.
            _first = null;
        }

        (IsHeld, _second) = (false, null);
        return isDoubleClick;
    }

    /// <summary>What came before is no part of a double click: the window has moved, or the user has pressed in the content.</summary>
    public void Forget()
    {
        FieldHelper.Clear(ref _first);
        FieldHelper.Clear(ref _second);
    }

    private static bool IsNear(SDL_Point a, SDL_Point b) => Math.Abs(a.x - b.x) <= Distance && Math.Abs(a.y - b.y) <= Distance;
}
