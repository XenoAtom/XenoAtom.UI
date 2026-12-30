// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Tests;

/// <summary>
/// A small app with all that a user goes through: a toolbar, a menu in a menu, a dialog and a toast. <see cref="AcceptanceTests"/> plays it in a test, and
/// XenoAtom.UI.Sdl.Checks in a real window.
/// </summary>
internal sealed class DocumentForm
{
    private readonly State<bool> _isChanged = new(true);
    private readonly State<string> _name = new("Prelude");

    public DocumentForm()
    {
        Save = new Command("Save", () =>
        {
            Log("saved");
            _isChanged.Value = false;
        })
        {
            Description = "Writes the piece to the disk",
            Gesture = KeyGesture.Primary(Key.S),
            CanExecute = () => _isChanged.Value,
        };
        Rename = new Command("Rename…", RenameAsync);
        Remove = new Command("Remove…", RemoveAsync);
        Undo = new Command("Undo", () => Log("undone"));
        SaveButton = new Button(Save);
        New = new Button("New").Click(() =>
        {
            Log("new");
            _isChanged.Value = true;
        });
        Pdf = new MenuItem("As a picture", () => Log("exported"));
        Export = new MenuItem("Export", new MenuItem("As sound", () => Log("sound")), Pdf);
        RemoveItem = new MenuItem(Remove);
        RenameItem = new MenuItem(Rename);
        Menu = new Menu(new MenuItem(Save), RenameItem, Export, new MenuSeparator(), RemoveItem);
        More = new Button("More");
        More.Click(() => Menu.Open(More));
        Name = new TextBox().Name("Name").Text(_name).Tooltip("How others find the piece");
        Copy = new MenuItem("Copy", () => Log("copied"));
        Name.ContextMenu(new Menu(Copy, new MenuItem("Paste", () => Log("pasted")), new MenuItem("Clear", () => Log("cleared")), new MenuItem("Look up", () => Log("looked up"))));
    }

    public Command Save { get; }

    public Command Rename { get; }

    public Command Remove { get; }

    public Command Undo { get; }

    public Button New { get; }

    public Button SaveButton { get; }

    public Button More { get; }

    /// <summary>Gets the field of the form.</summary>
    public TextBox Name { get; }

    /// <summary>Gets the field in the dialog that renames.</summary>
    public TextBox? NewName { get; private set; }

    /// <summary>Gets the first item of the context menu of the field.</summary>
    public MenuItem Copy { get; }

    public Menu Menu { get; }

    public MenuItem Export { get; }

    public MenuItem Pdf { get; }

    public MenuItem RenameItem { get; }

    public MenuItem RemoveItem { get; }

    /// <summary>Gets what the user has done.</summary>
    public string Done { get; private set; } = "";

    /// <summary>Gets the last dialog, also after its end.</summary>
    public Dialog? Dialog { get; private set; }

    public Toast? Toast { get; private set; }

    public Window CreateWindow(double width, double height)
    {
        var window = new Window("Piece")
        {
            Width = width,
            Height = height,
            Content = new VStack(new HStack(New, SaveButton, More).Spacing(8).FocusScope(FocusScope.Group), Name).Spacing(8).Padding(8),
        };
        window.Commands.Add(Save);
        return window;
    }

    public string TakeDone()
    {
        var done = Done;
        Done = "";
        return done;
    }

    /// <summary>Gets the text of the control with the keyboard.</summary>
    public static string? GetFocused(Window window) => window.FocusedVisual switch
    {
        MenuItem item => item.Command?.Text ?? (item.Label as TextBlock)?.Text,
        Button button => GetText(button),
        TextBox field => field.Name,
        var other => other?.GetType().Name,
    };

    /// <summary>Gets the text on a button, also of one that has an icon beside it.</summary>
    public static string? GetText(Button button) => button.Content switch
    {
        TextBlock text => text.Text,
        HStack row => string.Concat(row.UntrackedChildren.ToArray().OfType<TextBlock>().Select(static text => text.Text)),
        _ => null,
    };

    private async Task RenameAsync(CommandContext context)
    {
        var name = NewName = new TextBox { Text = _name.Value }.Name("New name").Tooltip("A short one");
        Dialog = new Dialog("Rename the piece", name, new DialogButton("Rename") { IsMain = true, CanChoose = () => name.Text.Length > 0 }, DialogButton.Cancel);
        var answer = await Dialog.ShowAsync(context.Source!);
        if (answer.IsMain)
        {
            _name.Value = name.Text;
        }

        Log(answer.IsMain ? $"renamed to {name.Text}" : answer.Text);
    }

    private async Task RemoveAsync(CommandContext context)
    {
        Dialog = new Dialog("Remove the piece?", new TextBlock("Its sounds stay in the library."), new DialogButton("Remove") { IsDangerous = true }, new DialogButton("Keep") { IsSafe = true });
        var answer = await Dialog.ShowAsync(context.Source!);
        Log(answer.Text);
        if (!answer.IsSafe)
        {
            Toast = Toast.Show(New, "The piece is in the trash", Undo);
        }
    }

    private void Log(string text) => Done += Done.Length == 0 ? text : $", {text}";
}
