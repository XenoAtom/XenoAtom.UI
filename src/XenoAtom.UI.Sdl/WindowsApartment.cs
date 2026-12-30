// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.Versioning;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// Makes the window thread a single-threaded apartment of COM. Drag and drop between programs needs one, in both directions. .NET starts a program in the other kind when its <c>Main</c>
/// has no <see cref="STAThreadAttribute"/>, and a program with top-level statements cannot have it.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class WindowsApartment
{
    /// <summary>Changes the current thread, before SDL starts. When the thread cannot change, windows work, but nothing can be dragged between them and other programs.</summary>
    public static void Enter()
    {
        var thread = Thread.CurrentThread;
        if (thread.GetApartmentState() != ApartmentState.STA)
        {
            // The thread leaves its apartment first: there is no way from one kind to the other.
            thread.TrySetApartmentState(ApartmentState.Unknown);
            thread.TrySetApartmentState(ApartmentState.STA);
        }
    }
}
