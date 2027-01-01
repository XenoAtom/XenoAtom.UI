// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.LongRuns;

/// <summary>The memory that native code has freed, and that the C library keeps for the next time.</summary>
internal static partial class FreeMemory
{
    /// <summary>
    /// Gives it back to the system. The C library of most Linux systems has a part of the memory for many threads, and keeps what is free in each. The compiler of .NET works on one
    /// thread after the other, so after an hour about 100 MB were free and still in the process. This would hide what grows without end.
    /// </summary>
    public static void GiveBack()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        try
        {
            _ = Trim(0);
        }
        catch (EntryPointNotFoundException)
        {
            // Other C libraries, such as the one of Alpine, have no such function.
        }
    }

    [LibraryImport("libc", EntryPoint = "malloc_trim")]
    private static partial int Trim(nuint pad);
}
