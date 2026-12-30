// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What a row of a list is. One never becomes another.</summary>
internal enum RowKind
{
    /// <summary>It shows an item.</summary>
    Item,

    /// <summary>It is the header of a group.</summary>
    Header,

    /// <summary>It stands for an item that is not here yet.</summary>
    Waiting,
}
