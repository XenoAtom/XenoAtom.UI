// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Samples;
using Gallery.Shell;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Gallery.Pages;

/// <summary>What the person presses.</summary>
internal static class ActPages
{
    private const string Group = "Act";

    public static GalleryPage[] All { get; } =
    [
        new("Button", Group, Icons.Cursor, "Does something at once. One main key in a view says what most people want next.")
        {
            Stage = static () =>
            {
                var text = new State<string>("Save");
                var button = new Button(new TextBlock(() => text.Value));
                return new Stage(
                    button,
                    Knob.Text("Content", text),
                    Knob.Choice("Kind", button.Bind.Kind),
                    Knob.Choice("IsChecked", button.Bind.IsChecked, (Knob.NotSet, null), ("No", false), ("Yes", true)),
                    Knob.Switch("IsEnabled", button.Bind.IsEnabled),
                    Knob.Value("IsPressed", () => button.IsPressed));
            },
            Examples =
            [
                new("Kinds", "The main key once in a view. Quiet keys stand in bars. A danger names what is lost.", static () => new WrapStack(
                    new Button("Main").Primary(),
                    new Button("Standard"),
                    new Button("Quiet").Kind(ButtonKind.Quiet),
                    new Button("Remove…").Kind(ButtonKind.Danger)) { Spacing = 8, LineSpacing = 8 }),
                new("Off", "A key without a body cannot be pressed.", static () => new WrapStack(
                    new Button("Main").Primary().IsEnabled(false),
                    new Button("Standard").IsEnabled(false),
                    new Button("Quiet").Kind(ButtonKind.Quiet).IsEnabled(false)) { Spacing = 8, LineSpacing = 8 }),
                new("Held", "It acts again and again while it is held.", static () =>
                {
                    var count = new State<int>(0);
                    return new HStack(new Button("Forward") { IsRepeating = true }.Click(() => count.Value++), new TextBlock(() => $"{count.Value} steps")).Spacing(8);
                }),
            ],
            Sample = ("ButtonSample.cs", ButtonSample.Create),
            Keys = [("Enter, Space", "Presses the button"), ("Tab", "Goes to the next one")],
            Doc = "doc/controls.md",
        },
        new("Split button", Group, Icons.ChevronDown, "A button with an action, and an arrow with others of the same kind.")
        {
            Stage = static () =>
            {
                var button = CreateSplit("Install");
                return new Stage(
                    button,
                    Knob.Choice("Kind", button.Bind.Kind),
                    Knob.Value("IsMenuOpen", () => button.IsMenuOpen),
                    Knob.Switch("IsEnabled", button.Bind.IsEnabled));
            },
            Examples =
            [
                new("Kinds", "As with a button, the main one is there once in a view.", static () => new WrapStack(
                    CreateSplit("Main").Kind(ButtonKind.Primary),
                    CreateSplit("Standard"),
                    CreateSplit("Quiet").Kind(ButtonKind.Quiet)) { Spacing = 8, LineSpacing = 8 }),
                new("Off", null, static () => new WrapStack(
                    CreateSplit("Main").Kind(ButtonKind.Primary).IsEnabled(false),
                    CreateSplit("Standard").IsEnabled(false)) { Spacing = 8, LineSpacing = 8 }),
            ],
            Sample = ("SplitButtonSample.cs", SplitButtonSample.Create),
            Keys = [("Enter, Space", "Does the action, or opens the menu on the arrow"), ("Left, Right", "Goes to the arrow and back"), ("Down", "Opens the menu")],
            Doc = "doc/popups.md",
        },
        new("Command", Group, Icons.Bolt, "An action with its name, its icon and its keys. Buttons and menus show it, and it is off everywhere at once.")
        {
            Examples =
            [
                new("With an icon", null, static () => new WrapStack(
                    new Button(new Command("Save", static () => { }) { Icon = Icons.Save }).Primary(),
                    new Button(new Command("Print", static () => { }) { Icon = Icons.Print }),
                    new Button(new Command("Share", static () => { }) { Icon = Icons.Share }).Kind(ButtonKind.Quiet)) { Spacing = 8, LineSpacing = 8 }),
                new("Only the icon", "The hint has the name and the keys.", static () => new HStack(
                    Button.IconOnly(new Command("Undo", static () => { }) { Icon = Icons.Undo, Gesture = KeyGesture.Primary(Key.Z) }).Kind(ButtonKind.Quiet),
                    Button.IconOnly(new Command("Redo", static () => { }) { Icon = Icons.Redo, Gesture = KeyGesture.Primary(Key.Z, KeyModifiers.Shift) }).Kind(ButtonKind.Quiet),
                    Button.IconOnly(new Command("Print", static () => { }) { Icon = Icons.Print }).Kind(ButtonKind.Quiet).IsEnabled(false)).Spacing(2)),
                new("While it runs", "A second press waits until the first one has ended.", static () => new Button(new Command("Sync", static () => Task.Delay(2000)) { Icon = Icons.Sync })),
            ],
            Sample = ("CommandSample.cs", CommandSample.Create),
            Doc = "doc/input.md",
        },
        new("Drag and drop", Group, Icons.Grip, "Something that the person takes with the pointer and drops on something else: rows on another place, files of another app on a window.")
        {
            Examples =
            [
                new("A board that takes things", "Drag them down here, or bring pictures from the Finder or the Explorer. What is on the board can move, and can be dragged into another app.", DragExamples.CreateBoard),
                new("A row that takes a file", "Send one of the pictures above to somebody, or a file from another app.", DragExamples.CreatePeople),
                new("Tiles that change places", null, DragExamples.CreateAlbum),
                new("Into a folder", "A folder opens when you rest above it.", DragExamples.CreateFolders),
            ],
            Keys = [("Alt+Up, Alt+Down", "Moves the current row, or the selected ones"), ("Ctrl+X, Ctrl+V or ⌘X, ⌘V", "Moves them after the current row of the other list"), ("Esc", "Ends the drag without a drop")],
            Sample = ("DragDropSample.cs", DragDropSample.Create),
            Doc = "doc/drag-and-drop.md",
        },
        new("Drop zone", Group, Icons.Upload, "A place for files or other things that somebody drops. It says what it takes, what happens now, and why it refuses something.")
        {
            Stage = static () =>
            {
                var zone = new DropZone("Drop pictures here") { Hint = "JPG or PNG", Icon = Icons.Image, Height = 240, Content = new TextBlock("What was dropped is here") }.TakeFiles(static _ => { }, new FileDialogFilter("Pictures", ["jpg", "png"]));
                return new Stage(
                    zone,
                    Knob.Choice("Title", zone.Bind.Title, ("Pictures", "Drop pictures here"), ("Long", "Drop the pictures of your last trip here")),
                    Knob.Choice("Hint", zone.Bind.Hint, (Knob.NotSet, null), ("JPG or PNG", "JPG or PNG")),
                    Knob.Switch("ShowsContent", zone.Bind.ShowsContent),
                    Knob.Switch("IsOverlay", zone.Bind.IsOverlay),
                    Knob.Switch("IsEnabled", zone.Bind.IsEnabled),
                    Knob.Value("State", () => $"{zone.State}")) { FillsWidth = true };
            },
            Sample = ("DropZoneSample.cs", DropZoneSample.Create),
            Keys = [("Ctrl+V or ⌘V", "Takes what was copied")],
            Doc = "doc/drag-and-drop.md",
        },
        new("Link", Group, Icons.Link, "Leads somewhere: to a page of the web, to a mail, or to another place of the app.")
        {
            Stage = static () =>
            {
                var link = new Link("Read the guide", new Uri("https://xenoatom.github.io"));
                return new Stage(link, Knob.Choice("Text", link.Bind.Text, (Knob.NotSet, null), ("Read the guide", "Read the guide")), Knob.Switch("IsEnabled", link.Bind.IsEnabled));
            },
            Examples = [new("Nothing opens it", "A link opens pages and mails, and nothing else. Of another address it only shows the text, which can be copied.", static () => new Link("A file", new Uri("file:///notes.txt")))],
            Sample = ("LinkSample.cs", LinkSample.Create),
            Keys = [("Enter, Space", "Opens the link")],
            Doc = "doc/display.md",
        },
        new("Menu", Group, Icons.Menu, "What can be done here, one below the other. It opens from a button or with the right button of the mouse.")
        {
            Examples =
            [
                new("With the right button", "It opens at the pointer. Shift+F10 opens it too, and so does a finger that stays.", static () =>
                {
                    var said = new State<string>("Click here with the right button");
                    return new Plate(new TextBlock(() => said.Value)) { Padding = new InsetsF64(16), MinHeight = 64 }.ContextMenu(new Menu(
                        new MenuItem("Cut", () => said.Value = "Cut").Icon(Icons.Cut),
                        new MenuItem("Copy", () => said.Value = "Copy").Icon(Icons.Copy),
                        new MenuItem("Paste", () => said.Value = "Paste").Icon(Icons.Paste),
                        new MenuSeparator(),
                        new MenuItem("Remove", () => said.Value = "Remove") { IsDanger = true, Icon = Icons.Trash }));
                }),
                new("Icons, keys, marks", null, static () =>
                {
                    var isShown = new State<bool>(true);
                    return Opener("Open the menu", new Menu(
                        new MenuItem(new Command("Save", static () => { }) { Icon = Icons.Save, Gesture = KeyGesture.Primary(Key.S) }),
                        new MenuItem(new Command("Print", static () => { }) { Icon = Icons.Print, CanExecute = static () => false }),
                        new MenuSeparator(),
                        new MenuItem(new Command("Show the list", () => isShown.Value = !isShown.Value) { CheckedWhen = () => isShown.Value }),
                        new MenuItem("More", new MenuItem("One", static () => { }), new MenuItem("Two", static () => { })),
                        new MenuSeparator(),
                        new MenuItem("Remove…", static () => { }) { IsDanger = true }));
                }),
            ],
            Sample = ("MenuSample.cs", MenuSample.Create),
            Keys = [("Up, Down", "Goes to another entry"), ("Right, Left", "Opens and closes a menu in the menu"), ("Enter, Space", "Does what the entry says"), ("Esc", "Closes it"), ("A letter", "Goes to the next entry that begins with it")],
            Doc = "doc/popups.md",
        },
    ];

    private static SplitButton CreateSplit(string text) => new(text, new Menu(new MenuItem("For all users", static () => { }), new MenuItem("Download only", static () => { })));

    private static Visual Opener(string text, Menu menu)
    {
        var button = new Button(text);
        return button.Click(() => menu.Open(button));
    }
}
