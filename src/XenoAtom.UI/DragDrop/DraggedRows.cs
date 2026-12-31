// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.DragDrop;

/// <summary>The rows of a list that somebody drags, or has cut or copied.</summary>
internal abstract class DraggedRows
{
    /// <summary>Gets the list, the tree or the grid from which they come.</summary>
    public abstract Visual View { get; }

    /// <summary>Gets how many there are.</summary>
    public abstract int Count { get; }

    /// <summary>Gets the size of the row in the hand.</summary>
    public abstract SizeF64 Size { get; }

    /// <summary>Gets where the row in the hand is in the window, or <see langword="null"/> when nobody can see it.</summary>
    public abstract RectF64? FindPlace();

    /// <summary>Makes a second row for the same item, for the picture at the pointer.</summary>
    public abstract Visual? CreatePicture();

    /// <summary>The rows leave their place: they are only shadows there from now on.</summary>
    public abstract void Lift();

    /// <summary>The drag has ended. What was lifted is a row again.</summary>
    public abstract void PutDown();
}
