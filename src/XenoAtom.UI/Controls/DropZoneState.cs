// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What a <see cref="DropZone"/> shows now.</summary>
public enum DropZoneState
{
    /// <summary>Nothing happens.</summary>
    Rest,

    /// <summary>Somebody drags something that it takes, and is somewhere else with it.</summary>
    Offered,

    /// <summary>What is dragged is over it, and it takes it.</summary>
    Over,

    /// <summary>What is dragged is over it, and it does not take it.</summary>
    Refused,

    /// <summary>It works with what it has got.</summary>
    Working,

    /// <summary>The work is done. This is seen for a moment.</summary>
    Done,

    /// <summary>The work has failed. This is seen until the next drop.</summary>
    Failed,
}
