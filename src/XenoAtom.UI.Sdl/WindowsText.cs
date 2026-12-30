// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace XenoAtom.UI.Sdl;

/// <summary>The texts that Windows gives in messages of their own, after the ones of their keys.</summary>
[SupportedOSPlatform("windows")]
internal static partial class WindowsText
{
    private const uint Character = 0x0102, DeadCharacter = 0x0103, Remove = 1;

    /// <summary>
    /// Handles the characters of the keys that SDL has already told. SDL can stop between a key and its character. When the window begins or ends to take texts there, the
    /// letter comes twice or is lost.
    /// </summary>
    public static void Finish()
    {
        while (PeekMessageW(out var message, 0, Character, DeadCharacter, Remove) != 0)
        {
            DispatchMessageW(message);
        }
    }

    [LibraryImport("user32.dll")]
    private static partial int PeekMessageW(out Message message, nint window, uint first, uint last, uint remove);

    [LibraryImport("user32.dll")]
    private static partial nint DispatchMessageW(in Message message);

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Kind;
        public nuint First;
        public nint Second;
        public uint Time;
        public int X;
        public int Y;
        public uint Private;
    }
}
