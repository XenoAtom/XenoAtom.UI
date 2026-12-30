// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>What has several menus of which one is open, such as a <see cref="MenuBar"/>.</summary>
internal interface IMenuHost
{
    /// <summary>The pointer moves beside the open menu.</summary>
    /// <param name="position">Its place in the window.</param>
    void OnPointerOutside(PointF64 position);

    /// <summary>The user presses beside the open menu, which closes.</summary>
    /// <param name="position">The place in the window.</param>
    /// <returns>The visual that gets the press and opens the next menu, or <see langword="null"/>.</returns>
    Visual? OnPressOutside(PointF64 position);

    /// <summary>A key comes to the open menu, or to one that was opened in it.</summary>
    /// <returns>Whether it was for the host.</returns>
    bool OnMenuKey(in KeyEvent e);

    /// <summary>An arrow leaves the open menu at one of its sides, so the next menu opens.</summary>
    /// <param name="step">1 or -1.</param>
    void MoveToMenu(int step);

    /// <summary>All menus have closed, and a command is about to run.</summary>
    /// <returns>The visual that has the keyboard again, for which the command runs, or <see langword="null"/>.</returns>
    Visual? LeaveMenus();
}
