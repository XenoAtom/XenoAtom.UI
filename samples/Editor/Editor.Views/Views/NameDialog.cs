// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Editor.Views;

/// <summary>Asks for the name of something new.</summary>
internal static class NameDialog
{
    /// <summary>Asks.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="title">What it is about.</param>
    /// <param name="action">What the button says.</param>
    /// <param name="hint">What somebody can write, below the field.</param>
    /// <param name="name">The name that is there at first.</param>
    /// <param name="check">Gets why a name is not possible, or <see langword="null"/>.</param>
    /// <returns>The name, or <see langword="null"/> when somebody does not want it any more.</returns>
    public static async Task<string?> AskAsync(EditorContext context, string title, string action, string hint, string name, Func<string, string?> check)
    {
        var text = new State<string>(name);
        var field = new TextBox { Name = "Name", HorizontalAlignment = HorizontalAlignment.Stretch }.Text(text);
        var error = new Computed<string?>(() => check(text.Value));
        var content = new VStack(
            field,
            new TextBlock(() => text.Value.Length > 0 && error.Value is { } wrong ? wrong : hint) { Kind = TextKind.Caption, Wrapping = TextWrapping.Wrap }.Color(() => text.Value.Length > 0 && error.Value is not null ? ThemeColor.Fault : ThemeColor.InkSoft))
        { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch }.MinWidth(() => 380 * context.TextScale);
        var button = new DialogButton(action) { IsMain = true, CanChoose = () => error.Value is null };
        return await new Dialog(title, content, button, DialogButton.Cancel).ShowAsync(context.Window.Content!) == button ? text.Peek() : null;
    }

    /// <summary>Gets why a way to something new is not possible, or <see langword="null"/>. It can have folders that are not there yet.</summary>
    /// <param name="way">The way, with <c>/</c> between its parts.</param>
    public static string? CheckWay(string way)
    {
        foreach (var part in way.TrimEnd('/').Split('/'))
        {
            if (Files.Model.FileNames.Check(part) is { } wrong)
            {
                return wrong;
            }
        }

        return null;
    }
}
