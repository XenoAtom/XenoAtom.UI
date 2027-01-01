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
        new("The files of a project", "The color and the letter say what has changed since the last commit. Point at a file to add it or to undo it. Ctrl or Shift selects several, and the menu is for all of them.", static () => PageView.WithCode(TreeFilesSample.Create(), "TreeFilesSample.cs")),
        new("What to install", "A box counts for all that is in it. Space checks the current row, and Ctrl+Space selects it.", static () => PageView.WithCode(TreeChecksSample.Create(), "TreeChecksSample.cs")),
        new("Folders on a server", "Each folder is read when somebody opens it. One fails the first time: its row says why, and has a button to try again.", static () => PageView.WithCode(TreeSample.Create(), "TreeSample.cs")),
    ];
}
