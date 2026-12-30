// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>Why the UI thread has run.</summary>
[Flags]
internal enum WakeReasons
{
    None = 0,
    Input = 1,
    Window = 2,
    Code = 4,
}
