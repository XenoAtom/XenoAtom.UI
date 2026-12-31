// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>Whether there is a picture, and otherwise why not, see <see cref="PictureResult.Status"/>.</summary>
public enum PictureStatus
{
    /// <summary>There is one.</summary>
    Ready,

    /// <summary>The window has no scene yet. Ask again later.</summary>
    NotReady,

    /// <summary>The target has left its window.</summary>
    Gone,

    /// <summary>Nothing of the target can be seen: it is hidden, outside of the window, or cut off by something around it.</summary>
    NotVisible,
}
