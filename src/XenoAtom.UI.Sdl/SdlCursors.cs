// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl;

/// <summary>The cursors of the system. Each is made when a window needs it for the first time, and lives until the end.</summary>
internal sealed class SdlCursors : IDisposable
{
    private readonly SDL_Cursor[] _cursors = new SDL_Cursor[(int)CursorShape.None];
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
            SDL_HideCursor();
        }
        else
        {
            SDL_SetCursor(Get(shape));
            if (_current == CursorShape.None)
            {
                SDL_ShowCursor();
            }
        }

        _current = shape;
    }

    public void Dispose()
    {
        foreach (ref var cursor in _cursors.AsSpan())
        {
            if (cursor != default)
            {
                SDL_DestroyCursor(cursor);
                cursor = default;
            }
        }
    }

    internal static SDL_SystemCursor GetSystemCursor(CursorShape shape) => shape switch
    {
        CursorShape.Text => SDL_SystemCursor.SDL_SYSTEM_CURSOR_TEXT,
        CursorShape.Hand => SDL_SystemCursor.SDL_SYSTEM_CURSOR_POINTER,
        CursorShape.Wait => SDL_SystemCursor.SDL_SYSTEM_CURSOR_WAIT,
        CursorShape.Progress => SDL_SystemCursor.SDL_SYSTEM_CURSOR_PROGRESS,
        CursorShape.Crosshair => SDL_SystemCursor.SDL_SYSTEM_CURSOR_CROSSHAIR,
        CursorShape.Move => SDL_SystemCursor.SDL_SYSTEM_CURSOR_MOVE,
        CursorShape.NotAllowed => SDL_SystemCursor.SDL_SYSTEM_CURSOR_NOT_ALLOWED,
        CursorShape.ResizeHorizontal => SDL_SystemCursor.SDL_SYSTEM_CURSOR_EW_RESIZE,
        CursorShape.ResizeVertical => SDL_SystemCursor.SDL_SYSTEM_CURSOR_NS_RESIZE,
        CursorShape.ResizeFalling => SDL_SystemCursor.SDL_SYSTEM_CURSOR_NWSE_RESIZE,
        CursorShape.ResizeRising => SDL_SystemCursor.SDL_SYSTEM_CURSOR_NESW_RESIZE,
        _ => SDL_SystemCursor.SDL_SYSTEM_CURSOR_DEFAULT,
    };

    private SDL_Cursor Get(CursorShape shape)
    {
        ref var cursor = ref _cursors[(int)shape];
        if (cursor == default)
        {
            cursor = SDL_CreateSystemCursor(GetSystemCursor(shape));
        }

        // A system without this one shows the arrow.
        return cursor != default ? cursor : SDL_GetDefaultCursor();
    }
}
