// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Sdl;

// What only the tests and XenoAtom.UI.Sdl.Checks use. No program contains it.
internal static unsafe partial class SDL
{
    public static nint[]? GetWindows(out int count) => Take((nint*)SDL_GetWindows(out count), count);

    public static string GetWindowTitle(nint window) => Marshal.PtrToStringUTF8(SDL_GetWindowTitle(window)) ?? "";

    [LibraryImport(Library, EntryPoint = "SDL_ClearClipboardData")]
    [return: MarshalAs(UnmanagedType.U1)]
    public static partial bool ClearClipboardData();

    [LibraryImport(Library, EntryPoint = "SDL_CursorVisible")]
    [return: MarshalAs(UnmanagedType.U1)]
    public static partial bool CursorVisible();

    [LibraryImport(Library, EntryPoint = "SDL_GetTextInputArea")]
    [return: MarshalAs(UnmanagedType.U1)]
    public static partial bool GetTextInputArea(nint window, out Rect rect, out int cursor);

    [LibraryImport(Library, EntryPoint = "SDL_GetWindowBordersSize")]
    [return: MarshalAs(UnmanagedType.U1)]
    public static partial bool GetWindowBordersSize(nint window, out int top, out int left, out int bottom, out int right);

    [LibraryImport(Library, EntryPoint = "SDL_HasEvents")]
    [return: MarshalAs(UnmanagedType.U1)]
    public static partial bool HasEvents(uint minType, uint maxType);

    [LibraryImport(Library, EntryPoint = "SDL_HideWindow")]
    [return: MarshalAs(UnmanagedType.U1)]
    public static partial bool HideWindow(nint window);

    [LibraryImport(Library, EntryPoint = "SDL_TextInputActive")]
    [return: MarshalAs(UnmanagedType.U1)]
    public static partial bool TextInputActive(nint window);

    [LibraryImport(Library)]
    private static partial nint SDL_GetWindows(out int count);

    [LibraryImport(Library)]
    private static partial nint SDL_GetWindowTitle(nint window);
}
