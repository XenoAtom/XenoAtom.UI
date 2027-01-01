// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Something that counts the lines of a <see cref="CellAxis"/>, such as merged cells or a selection, and follows when lines come and go.</summary>
internal interface ICellAxisFollower
{
    /// <summary>Takes over the changes of the axis. Called after each change of its lines, and before it forgets the oldest changes.</summary>
    void Follow();
}
