// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SDL3;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>The part that remembers the place of a window by its key.</summary>
internal sealed partial class SdlWindow
{
    // How much of the title must be on a display, in the coordinates of SDL. Otherwise nobody could move the window.
    private const int MinVisible = 80;

    private string? _key;
    private SdlPlacement _placement;

    /// <summary>Changes a request to the size and the state that the window had when it was closed.</summary>
    private static WindowRequest Remember(SdlPlatform platform, in WindowRequest request, out SdlPlacement? placement)
    {
        placement = request is { Key: { } key, Kind: WindowKind.Normal } ? platform.Placements.Find(key) : null;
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
        if (last is { } placement && !_platform.IsWayland && IsOnADisplay(placement))
        {
            SDL.SetWindowPosition(_handle, placement.X, placement.Y);
        }

        _placement = new SdlPlacement(0, 0, request.Size, false);
        UpdatePlacement();
    }

    /// <summary>Gets whether a user can take the window at its title: it lies on the upper edge of the content or above it.</summary>
    private static bool IsOnADisplay(SdlPlacement placement)
    {
        var title = new SDL.Rect { X = placement.X, Y = placement.Y, W = Math.Max(MinVisible, (int)placement.Size.Width), H = 1 };
        var displays = SDL.GetDisplays(out _) ?? [];
        foreach (var display in displays)
        {
            if (SDL.GetDisplayUsableBounds(display, out var bounds)
                && title.Y >= bounds.Y && title.Y < bounds.Y + bounds.H
                && Math.Min(title.X + title.W, bounds.X + bounds.W) - Math.Max(title.X, bounds.X) >= MinVisible)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The window is at another place or has another size. While it fills the display, the last one before counts.</summary>
    private void UpdatePlacement()
    {
        if (_key is not null && (GetSizeState() | (_state & WindowState.Hidden)) == 0 && SDL.GetWindowPosition(_handle, out var x, out var y))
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
