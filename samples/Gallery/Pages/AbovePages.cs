// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Samples;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;

namespace Gallery.Pages;

/// <summary>What comes above the window for a moment.</summary>
internal static class AbovePages
{
    private const string Group = "Above";

    public static GalleryPage[] All { get; } =
    [
        new("Tooltip", Group, Icons.Help, "Explains something when the pointer rests on it or the keyboard reaches it. The app should make sense without it.")
        {
            Examples =
            [
                new("One line and several", null, static () => new WrapStack(
                    new Button("Short").Tooltip("Gets what others have changed"),
                    new Button("Long").Tooltip("Gets what others have changed, and sends what you have changed here. Both sides have the same afterwards.")) { Spacing = 8, LineSpacing = 8 }),
            ],
            Sample = ("TooltipSample.cs", TooltipSample.Create),
            Doc = "site/docs/dialogs.md",
        },
        new("Popup", Group, Icons.External, "Shows anything at a place in the window. Click outside it or press Esc to close it.")
        {
            Examples =
            [
                new("Sides", "It goes to the other side when there is no room.", static () => new WrapStack(
                    Opener("Below", PopupSide.Bottom), Opener("Above", PopupSide.Top), Opener("Beside", PopupSide.Right)) { Spacing = 8, LineSpacing = 8 }),
            ],
            Sample = ("PopupSample.cs", PopupSample.Create),
            Keys = [("Esc", "Closes it, and the keyboard goes back")],
            Doc = "site/docs/dialogs.md",
        },
        new("Command palette", Group, Icons.Search, "Finds any command of the app by part of its name. Recently used ones come first.")
        {
            Sample = ("CommandPaletteSample.cs", CommandPaletteSample.Create),
            Keys = [("Up, Down", "Goes to the command above or below"), ("Page Up, Page Down", "Goes as far as the list is high"), ("Enter", "Runs the chosen command"), ("Esc", "Closes it, and the keyboard goes back")],
            Doc = "site/docs/menus.md",
        },
        new("Dialog", Group, Icons.Message, "A question that needs an answer before the work goes on. Its buttons are verbs, never Yes and No.")
        {
            Examples =
            [
                new("With a field", null, static () =>
                {
                    var button = new Button("Rename…");
                    var name = new State<string>("Take 7");
                    button.Clicked += async (_, _) =>
                    {
                        var box = new TextBox { Text = name.Value, Width = 260 };
                        var form = new Form(new Field("Name", box) { IsRequired = true });
                        var rename = new DialogButton("Rename") { IsMain = true, Check = form.Check };
                        if (await new Dialog("Rename the take", form, rename, DialogButton.Cancel).ShowAsync(button) == rename)
                        {
                            name.Value = box.Text;
                        }
                    };
                    return new HStack(button, new TextBlock(() => name.Value)).Spacing(8);
                }),
            ],
            Sample = ("DialogSample.cs", DialogSample.Create),
            Keys = [("Enter", "The main answer"), ("Esc", "The answer that changes nothing")],
            Doc = "site/docs/dialogs.md",
        },
        new("Toast", Group, Icons.Bell, "Says that something has happened, then goes away by itself. What people must know belongs in the window.")
        {
            Examples =
            [
                new("With a lamp", "The lamp has a word. A color alone says nothing.", static () =>
                {
                    var button = new Button("Install");
                    return button.Click(() => Toast.Show(button, new Lamp("The update is installed", LampState.Ok)));
                }),
                new("StaysOpen", "While the work goes on. Then it has its eight beats.", static () =>
                {
                    Toast? toast = null;
                    var isCopying = new State<bool>(false);
                    var button = new Button(new TextBlock(() => isCopying.Value ? "End" : "Copy"));
                    return button.Click(() =>
                    {
                        isCopying.Value = !isCopying.Value;
                        if (isCopying.Value)
                        {
                            toast = Toast.Show(button, new Lamp().Text(() => isCopying.Value ? "Copying 12 takes" : "12 takes are copied").State(() => isCopying.Value ? LampState.Busy : LampState.Ok));
                        }

                        toast!.StaysOpen = isCopying.Value;
                    });
                }),
            ],
            Sample = ("ToastSample.cs", ToastSample.Create),
            Doc = "site/docs/dialogs.md",
        },
    ];

    private static Visual Opener(string text, PopupSide side)
    {
        var button = new Button(text);
        var popup = new Popup(new TextBlock($"Side = {side}")) { Side = side };
        return button.Click(() => popup.Open(button));
    }
}
