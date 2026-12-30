// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace WindowsSample;

/// <summary>What gets a window of its own when it does not fit into the one that opens it, and the pictures of the pointer.</summary>
internal static class Popups
{
    public static Visual Create()
    {
        var last = new State<string>("nothing yet");
        var menuButton = new Button("Menu");
        var menu = CreateMenu(last);
        menuButton.Click(() => menu.Open(menuButton));

        var popupButton = new Button("Popup");
        var popup = new Popup(new VStack(new TextBlock("Higher than the room for it").Kind(TextKind.Title), new TextBlock("Move the window, and it comes along."), new Button("A button in it").Click(() => last.Value = "the button")).Spacing(160));
        popupButton.Click(() => popup.Open(popupButton));

        return new VStack(
            new TextBlock("Popups and pointers").Kind(TextKind.Title),
            new HStack(menuButton, popupButton, new Plate(new TextBlock("Right button here")).IsQuiet(true).Padding(8).ContextMenu(CreateMenu(last))).Spacing(8),
            new TextBlock(() => $"Last: {last.Value}"),
            new HStack(
                WithCursor("Hand", CursorShape.Hand),
                WithCursor("Text", CursorShape.Text),
                WithCursor("Edge", CursorShape.ResizeHorizontal),
                WithCursor("Not here", CursorShape.NotAllowed)).Spacing(8)).Spacing(12);
    }

    public static Menu CreateMenu(State<string> last) => new(
        new MenuItem("New", () => last.Value = "New"),
        new MenuItem("Recent", new MenuItem("One", () => last.Value = "One"), new MenuItem("Two", () => last.Value = "Two")),
        new MenuSeparator(),
        new MenuItem("Save", () => last.Value = "Save"),
        new MenuItem("Print", () => last.Value = "Print"),
        new MenuItem("Close", () => last.Value = "Close"));

    private static Visual WithCursor(string text, CursorShape cursor) => new Plate(new TextBlock(text)).IsQuiet(true).Padding(8).Cursor(cursor);
}
