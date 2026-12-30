// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>How much a line of a <see cref="LogDocument"/> matters. A filter can compare two of them.</summary>
public enum LogSeverity : byte
{
    /// <summary>Each small step, for somebody who looks for a fault.</summary>
    Trace,

    /// <summary>What helps the author of a program.</summary>
    Debug,

    /// <summary>What the program does. This is the usual one, and has no color.</summary>
    Info,

    /// <summary>Somebody should look at it. The program goes on.</summary>
    Warning,

    /// <summary>Something has failed.</summary>
    Error,

    /// <summary>The program cannot go on.</summary>
    Critical,
}
