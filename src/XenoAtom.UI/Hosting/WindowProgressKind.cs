// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>What the button of a window in the task bar shows of its work.</summary>
public enum WindowProgressKind
{
    /// <summary>Nothing works.</summary>
    None,

    /// <summary>Something works, and nobody knows how long.</summary>
    Unknown,

    /// <summary>Something works, and it is known how much is done.</summary>
    Known,

    /// <summary>Something has failed, and the user has not seen to it yet.</summary>
    Failed,
}
