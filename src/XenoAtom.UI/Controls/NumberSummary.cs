// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What the footer of a <see cref="DataGrid{T, TKey}"/> shows of all numbers in a <see cref="NumberColumn{T, TValue}"/>.</summary>
public enum NumberSummary
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>All of them together.</summary>
    Sum,

    /// <summary>The sum divided by how many there are.</summary>
    Average,

    /// <summary>The smallest one.</summary>
    Minimum,

    /// <summary>The largest one.</summary>
    Maximum,
}
