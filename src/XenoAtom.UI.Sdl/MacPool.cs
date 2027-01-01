// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// Holds what the libraries of macOS leave for later, until the end of a block. SDL has such a pool in each of its own functions, and the threads of .NET have none: what AppKit or the
/// driver of Vulkan leaves outside of one stays until the program ends, and a window with all that belongs to it can be there. On another system it does nothing.
/// </summary>
internal readonly ref partial struct MacPool
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    private readonly nint _pool;

    public MacPool() => _pool = OperatingSystem.IsMacOS() ? objc_autoreleasePoolPush() : 0;

    public void Dispose()
    {
        if (OperatingSystem.IsMacOS())
        {
            objc_autoreleasePoolPop(_pool);
        }
    }

    [LibraryImport(ObjC)]
    private static partial nint objc_autoreleasePoolPush();

    [LibraryImport(ObjC)]
    private static partial void objc_autoreleasePoolPop(nint pool);
}
