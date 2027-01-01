// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Samples;
using Gallery.Shell;

namespace Gallery.Pages;

/// <summary>The page of the tree: the examples below the side bar. Each is a part of a real app, and shows its code.</summary>
internal static class TreePage
{
    public static Example[] Examples { get; } =
    [
        new("The layers of a picture", "Drag the boat between the two waves. A line shows where it will be, and a group takes it too. Point at a layer to hide it or to lock it.", static () => PageView.WithCode(TreeLayersSample.Create(), "TreeLayersSample.cs")),
        new("The files of a project", "The color and the letter say what has changed since the last commit. Point at a file to add it to the next one, or to undo the change. Select several with Ctrl, \u2318 or Shift, and the menu is for all of them.", static () => PageView.WithCode(TreeFilesSample.Create(), "TreeFilesSample.cs")),
        new("What to install", "The box of a group stands for all in it. Space checks the current row, and Ctrl+Space selects it.", static () => PageView.WithCode(TreeChecksSample.Create(), "TreeChecksSample.cs")),
        new("Folders on a server", "Each folder is read when you open it. One fails the first time: a row says why, and has a button to try again.", static () => PageView.WithCode(TreeSample.Create(), "TreeSample.cs")),
    ];
}
