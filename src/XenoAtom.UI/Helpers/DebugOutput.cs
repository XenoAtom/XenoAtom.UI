// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

// The compiler leaves calls of Debug out of a release build without it.
#define DEBUG

using System.Diagnostics;

namespace XenoAtom.UI.Helpers;

/// <summary>Writes for a developer: to the debugger, and to the listeners of <see cref="Trace"/> in a program that uses this class.</summary>
/// <remarks>
/// <see cref="Debug"/> gives its lines to these listeners itself, as soon as the program touches them. A call of <see cref="Trace"/> here would bring them into
/// each native app, with time zones and the formats of dates.
/// </remarks>
internal static class DebugOutput
{
    public static void WriteError(string message) => Debug.WriteLine($"XenoAtom.UI error: {message}");

    public static void WriteWarning(string message) => Debug.WriteLine($"XenoAtom.UI warning: {message}");
}
