// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>The part that remembers the place of a window by its key.</summary>
internal sealed partial class SdlWindow
{
    // How much of the title must be on a display, in the coordinates of SDL. Otherwise nobody could move the window.
    private const int MinVisible = 80;

    private string? _key;
    private SdlPlacement _placement;

    // It is where it was when it was closed.
    private bool _hasPlace;

    /// <summary>Changes a request to the size and the state that the window had when it was closed. One that the user holds comes to the pointer.</summary>
    private static WindowRequest Remember(SdlPlatform platform, in WindowRequest request, out SdlPlacement? placement)
    {
        placement = request is { Key: { } key, Kind: WindowKind.Normal, Grip: null, PlacedIn: null } ? platform.Placements.Find(key) : null;
        if (placement is not { } last)
        {
            return request;
        }

        return request with
        {
            Size = request.SizeToContent ? request.Size : last.Size,

            // What the application asks for wins.
            State = request.State == WindowState.None && last.IsMaximized ? WindowState.Maximized : request.State,
        };
    }

    /// <summary>Brings a new window to where it was, when a display is still there.</summary>
    private void StartPlacement(in WindowRequest request, SdlPlacement? last)
    {
        _key = request.Key;

        // The window can fill the display until it is closed. Then it keeps this: its last place, or one on no display, so that the system finds one.
        _placement = new SdlPlacement(last?.X ?? int.MinValue, last?.Y ?? int.MinValue, request.Size, false);
        if (last is not null && !_platform.IsWayland && IsOnADisplay(_placement))
        {
            SDL_SetWindowPosition(_handle, _placement.X, _placement.Y);
            _hasPlace = true;
        }

        UpdateGrip();
        UpdatePlacement();
    }

    /// <summary>
    /// Brings a window that belongs to another one to the middle of it, or beside a part of it, and one that was seen in another one to its place there. It is not shown yet, and its size is known
    /// only now. With Wayland the compositor does it.
    /// </summary>
    private void PlaceAtOwner()
    {
        var other = _request.PlacedIn ?? _request.Owner;
        _request = _request with { PlacedIn = null };
        if (IsPopup || _hasPlace || IsHeld || _platform.IsWayland || other is not SdlWindow { _isDisposed: false } owner || GetSizeState() != 0
            || !SDL_GetWindowPosition(owner._handle, out var x, out var y) || !SDL_GetWindowSize(owner._handle, out var ownerWidth, out var ownerHeight)
            || !SDL_GetWindowSize(_handle, out var width, out var height) || !SDL_GetDisplayUsableBounds(SDL_GetDisplayForWindow(owner._handle), out var room))
        {
            return;
        }

        // It can come from a display with another scale, and gets the size that it has beside its owner.
        var units = owner.UnitsPerPoint;
        (width, height) = ((int)Math.Round(width * UnitsPerPoint / units), (int)Math.Round(height * UnitsPerPoint / units));
        var (left, top) = (x + ((ownerWidth - width) / 2), y + ((ownerHeight - height) / 2));
        if (_request.Placement is { Changes: not 0 } wanted)
        {
            var place = wanted.Find(new SizeF64(width * units, height * units), RectF64.FromSize((room.x - x) * units, (room.y - y) * units, room.w * units, room.h * units));
            (left, top) = (x + (int)Math.Round(place.Left / units), y + (int)Math.Round(place.Top / units));
        }

        // Its title can be reached.
        SDL_SetWindowPosition(_handle, Math.Max(room.x, Math.Min(left, room.x + room.w - width)), Math.Max(room.y, Math.Min(top, room.y + room.h - height)));
    }

    private static bool IsOnADisplay(SdlPlacement placement)
    {
        foreach (var display in SDL_GetDisplays() ?? [])
        {
            if (SDL_GetDisplayUsableBounds(display, out var bounds) && IsTitleOn(placement, bounds, SDL_GetDisplayContentScale(display)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets whether a user can take the window at its title: it lies on the upper edge of the content or above it.</summary>
    /// <param name="placement">Where the window would be.</param>
    /// <param name="bounds">The display without its bars, in the coordinates of SDL.</param>
    /// <param name="scale">The steps of these coordinates in one unit: 1 where they are points.</param>
    internal static bool IsTitleOn(SdlPlacement placement, SDL_Rect bounds, double scale)
    {
        var width = Math.Max(MinVisible, placement.Size.Width * (scale > 0 ? scale : 1));
        return placement.Y >= bounds.y && placement.Y < bounds.y + bounds.h
            && Math.Min(placement.X + width, bounds.x + bounds.w) - Math.Max(placement.X, bounds.x) >= MinVisible;
    }

    /// <summary>The window is at another place or has another size. While it fills the display, the last one before counts.</summary>
    private void UpdatePlacement()
    {
        if (_key is not null && (GetSizeState() | (_state & WindowState.Hidden)) == 0 && SDL_GetWindowPosition(_handle, out var x, out var y))
        {
            _placement = new SdlPlacement(x, y, _metrics.Size.Width > 0 ? _metrics.Size : _placement.Size, false);
        }
    }

    private void KeepPlacement()
    {
        // A window that nobody has seen was nowhere.
        if (_key is not null && _isShown)
        {
            var isMaximized = (GetSizeState() & WindowState.Maximized) != 0;
            _platform.Placements.Keep(_key, _placement with { IsMaximized = isMaximized });
        }
    }
}
