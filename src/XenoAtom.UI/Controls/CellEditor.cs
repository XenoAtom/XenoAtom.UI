// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What somebody writes with in a cell of a grid.</summary>
/// <param name="visual">The visual that takes the place of the cell.</param>
internal abstract class CellEditor<T>(Visual visual)
{
    public Visual Visual => visual;

    /// <summary>Gets whether the app can take the value.</summary>
    public abstract bool IsValid { get; }

    /// <summary>Gives the value to the app, when it is another one than before.</summary>
    /// <param name="item">The item as it is now.</param>
    public abstract void Write(T item);
}
