// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The part for a popup. SDL knows no anchor, so this class finds the place, from the place of the owner and the display. With Wayland nobody knows these,
/// and there SDL gives the compositor a place that it may change.
/// </summary>
internal sealed partial class SdlWindow
{
    private SdlWindow? _owner;
    private bool _isTransparent;
    private PointF64 _placeInOwner;

    // How often it was put back since it got its place. A limit, so that it never fights with another program for ever.
    private int _returns;

    public bool IsPopup => _owner is not null;

    /// <summary>Gets the window that has the keyboard for a popup, also over other popups.</summary>
    public SdlWindow Root => _owner is null ? this : _owner.Root;

    private unsafe SDL_Window CreatePopup(in WindowRequest request)
    {
        _owner = request.Owner is SdlWindow { _isDisposed: false } owner ? owner : throw new ArgumentException("A popup has an owner that is open.", nameof(request));
        _request = request;
        var visual = _platform.IsX11 ? X11Transparency.FindVisual(_owner._handle) : null;
        _isTransparent = !_platform.IsX11 || visual is not null;
        var place = FindPlace();
        var properties = SDL_CreateProperties();
        SdlException.Check(properties != 0);
        try
        {
            SDL_SetPointerProperty(properties, SDL_PROP_WINDOW_CREATE_PARENT_POINTER, (void*)_owner._handle.Handle);
            SDL_SetBooleanProperty(properties, SDL_PROP_WINDOW_CREATE_MENU_BOOLEAN, true);
            SDL_SetNumberProperty(properties, SDL_PROP_WINDOW_CREATE_X_NUMBER, place.x);
            SDL_SetNumberProperty(properties, SDL_PROP_WINDOW_CREATE_Y_NUMBER, place.y);
            SDL_SetNumberProperty(properties, SDL_PROP_WINDOW_CREATE_WIDTH_NUMBER, place.w);
            SDL_SetNumberProperty(properties, SDL_PROP_WINDOW_CREATE_HEIGHT_NUMBER, place.h);

            // The owner keeps the keyboard, and stays the active window.
            SDL_SetBooleanProperty(properties, SDL_PROP_WINDOW_CREATE_FOCUSABLE_BOOLEAN, false);
            SDL_SetBooleanProperty(properties, SDL_PROP_WINDOW_CREATE_HIDDEN_BOOLEAN, true);
            SDL_SetBooleanProperty(properties, SDL_PROP_WINDOW_CREATE_HIGH_PIXEL_DENSITY_BOOLEAN, true);
            SDL_SetBooleanProperty(properties, SDL_PROP_WINDOW_CREATE_BORDERLESS_BOOLEAN, true);
            SDL_SetBooleanProperty(properties, SDL_PROP_WINDOW_CREATE_TRANSPARENT_BOOLEAN, _isTransparent);
            SDL_SetBooleanProperty(properties, SDL_PROP_WINDOW_CREATE_METAL_BOOLEAN, (_platform.Surfaces.WindowFlags & SDL_WindowFlags.SDL_WINDOW_METAL) != 0);

            // SDL would move the content away from its anchor to have the shadow on the display too.
            SDL_SetBooleanProperty(properties, SDL_PROP_WINDOW_CREATE_CONSTRAIN_POPUP_BOOLEAN, _platform.IsWayland);
            if (visual is not null)
            {
                SDL_SetHint(SDL_HINT_VIDEO_X11_WINDOW_VISUALID, visual);
            }

            var window = SdlException.Check(SDL_CreateWindowWithProperties(properties));
            if (visual is not null && !X11Transparency.HasAlpha(window))
            {
                // It has got another one. The place is found again without the room for a shadow.
                _isTransparent = false;
                place = FindPlace();
                SDL_SetWindowSize(window, place.w, place.h);
                SDL_SetWindowPosition(window, place.x, place.y);
            }

            return window;
        }
        finally
        {
            if (visual is not null)
            {
                SDL_ResetHint(SDL_HINT_VIDEO_X11_WINDOW_VISUALID);
            }

            SDL_DestroyProperties(properties);
        }
    }

    /// <summary>Creates a window that is no popup, and through which what is behind it can be seen.</summary>
    private SDL_Window CreateTransparent(string title, int width, int height, SDL_WindowFlags flags, IPlatformWindow? owner)
    {
        var visual = _platform.IsX11 ? FindVisual(owner as SdlWindow) : null;
        _isTransparent = !_platform.IsX11 || visual is not null;
        if (visual is not null)
        {
            SDL_SetHint(SDL_HINT_VIDEO_X11_WINDOW_VISUALID, visual);
        }

        try
        {
            var window = SdlException.Check(SDL_CreateWindow(title, width, height, flags | (_isTransparent ? SDL_WindowFlags.SDL_WINDOW_TRANSPARENT : 0)));
            _isTransparent &= visual is null || X11Transparency.HasAlpha(window);
            return window;
        }
        finally
        {
            if (visual is not null)
            {
                SDL_ResetHint(SDL_HINT_VIDEO_X11_WINDOW_VISUALID);
            }
        }
    }

    /// <summary>X11 needs another visual for a transparent window. It is found with the help of a window, and the first one, such as a start picture, has no other.</summary>
    private static string? FindVisual(SdlWindow? other)
    {
        if (other is { _isDisposed: false })
        {
            return X11Transparency.FindVisual(other._handle);
        }

        var helper = SdlException.Check(SDL_CreateWindow("", 1, 1, SDL_WindowFlags.SDL_WINDOW_HIDDEN));
        try
        {
            return X11Transparency.FindVisual(helper);
        }
        finally
        {
            SDL_DestroyWindow(helper);
        }
    }

    /// <summary>The owner has another scale, so the same place in units is another one for SDL.</summary>
    public void PlaceAgain() => Place(_request);

    /// <summary>Changes the size and the place.</summary>
    private void Place(in WindowRequest request)
    {
        _request = request;
        var place = FindPlace();
        _returns = 0;
        SDL_SetWindowSize(_handle, place.w, place.h);
        SDL_SetWindowPosition(_handle, place.x, place.y);
        UpdateMetrics();
    }

    /// <summary>With X11, a window that is not shown yet does not move.</summary>
    private void PlaceShown()
    {
        if (IsPopup)
        {
            var (x, y) = GetPoints();
            SDL_SetWindowPosition(_handle, x, y);
        }
    }

    /// <summary>Gets the place in the owner in the coordinates of SDL.</summary>
    private (int X, int Y) GetPoints()
    {
        var units = Root.UnitsPerPoint;
        return ((int)Math.Round(_placeInOwner.X / units), (int)Math.Round(_placeInOwner.Y / units));
    }

    /// <summary>The driver decides only with the first frame whether the window can be transparent. When it cannot, there is no room for a shadow.</summary>
    private PresentResult CheckTransparency(PresentResult result)
    {
        if (_isTransparent && _surface.IsTransparent == false)
        {
            _isTransparent = false;
            _background = WindowBackground.Create(_handle);
            if (IsPopup)
            {
                Place(_request);
            }
            else
            {
                UpdateMetrics();
            }
        }

        return result;
    }

    private void OnPopupMoved()
    {
        if (!SDL_GetWindowPosition(_handle, out var x, out var y))
        {
            return;
        }

        if (_platform.IsWayland)
        {
            // The compositor moves a popup by itself.
            var units = Root.UnitsPerPoint;
            _placeInOwner = new PointF64(x * units, y * units);
            UpdateMetrics();
        }
        else if (_platform.IsX11 && GetPoints() is var place && place != (x, y) && _returns < 8)
        {
            // When the owner moves, SDL moves its popups to the last place that the X server has told. While a new one is on its way, this is the old one,
            // and the popup would stay there.
            _returns++;
            SDL_SetWindowPosition(_handle, place.X, place.Y);
        }
    }

    /// <summary>
    /// Finds the place in the coordinates of SDL, from the upper left corner of the owner. The units are those of the window of the application: the popup around
    /// this one can still have the scale of another display.
    /// </summary>
    private SDL_Rect FindPlace()
    {
        var units = Root.UnitsPerPoint;
        var insets = _isTransparent ? _request.Insets : default;
        var size = new SizeF64(_request.Size.Width - _request.Insets.Size.Width, _request.Size.Height - _request.Insets.Size.Height);
        var place = _request.Placement.Find(size, _owner!.GetRoom(_request.Placement.Anchor)).Inflate(insets);
        var (left, top) = ((int)Math.Round(place.Left / units), (int)Math.Round(place.Top / units));
        _placeInOwner = new PointF64(left * units, top * units);

        // One step too few, and a text would wrap.
        return new SDL_Rect { x = left, y = top, w = Math.Max(1, (int)Math.Ceiling((place.Width / units) - .001)), h = Math.Max(1, (int)Math.Ceiling((place.Height / units) - .001)) };
    }

    /// <summary>Gets the part of the display in which a popup can be, in units from the upper left corner of this window.</summary>
    private RectF64 GetRoom(RectF64 anchor)
    {
        var units = UnitsPerPoint;
        var (x, y) = GetOrigin();
        var center = new SDL_Point { x = x + (int)Math.Round(anchor.Center.X / units), y = y + (int)Math.Round(anchor.Center.Y / units) };
        if (_platform.IsWayland || SDL_GetDisplayForPoint(in center).Value is not (not 0 and var display) || !SDL_GetDisplayUsableBounds(display, out var bounds))
        {
            return new RectF64(double.NegativeInfinity, double.NegativeInfinity, double.PositiveInfinity, double.PositiveInfinity);
        }

        return RectF64.FromSize((bounds.x - x) * units, (bounds.y - y) * units, bounds.w * units, bounds.h * units);
    }

    /// <summary>Gets the place of the content on the desktop, in the coordinates of SDL.</summary>
    public (int X, int Y) GetOrigin()
    {
        if (_owner is null)
        {
            SDL_GetWindowPosition(_handle, out var left, out var top);
            return (left, top);
        }

        var (x, y) = _owner.GetOrigin();
        var units = _owner.UnitsPerPoint;
        return (x + (int)Math.Round(_placeInOwner.X / units), y + (int)Math.Round(_placeInOwner.Y / units));
    }
}
