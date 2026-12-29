// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SDL3;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl;

/// <summary>The cursors of the system. Each is made when a window needs it for the first time, and lives until the end.</summary>
internal sealed class SdlCursors : IDisposable
{
    private readonly nint[] _cursors = new nint[(int)CursorShape.None];
    private CursorShape _current = CursorShape.Default;

    /// <summary>Changes the cursor of the program. SDL has only one for all windows.</summary>
    public void Apply(CursorShape shape)
    {
        if (shape == _current)
        {
            return;
        }

        if (shape == CursorShape.None)
        {
            SDL.HideCursor();
        }
        else
        {
            SDL.SetCursor(Get(shape));
            if (_current == CursorShape.None)
            {
                SDL.ShowCursor();
            }
        }

        _current = shape;
    }

    public void Dispose()
    {
        foreach (ref var cursor in _cursors.AsSpan())
        {
            if (cursor != 0)
            {
                SDL.DestroyCursor(cursor);
                cursor = 0;
            }
        }
    }

    internal static SDL.SystemCursor GetSystemCursor(CursorShape shape) => shape switch
    {
        CursorShape.Text => SDL.SystemCursor.Text,
        CursorShape.Hand => SDL.SystemCursor.Pointer,
        CursorShape.Wait => SDL.SystemCursor.Wait,
        CursorShape.Progress => SDL.SystemCursor.Progress,
        CursorShape.Crosshair => SDL.SystemCursor.Crosshair,
        CursorShape.Move => SDL.SystemCursor.Move,
        CursorShape.NotAllowed => SDL.SystemCursor.NotAllowed,
        CursorShape.ResizeHorizontal => SDL.SystemCursor.EWResize,
        CursorShape.ResizeVertical => SDL.SystemCursor.NSResize,
        CursorShape.ResizeFalling => SDL.SystemCursor.NWSEResize,
        CursorShape.ResizeRising => SDL.SystemCursor.NESWResize,
        _ => SDL.SystemCursor.Default,
    };

    private nint Get(CursorShape shape)
    {
        ref var cursor = ref _cursors[(int)shape];
        if (cursor == 0)
        {
            cursor = SDL.CreateSystemCursor(GetSystemCursor(shape));
        }

        // A system without this one shows the arrow.
        return cursor != 0 ? cursor : SDL.GetDefaultCursor();
    }
}
