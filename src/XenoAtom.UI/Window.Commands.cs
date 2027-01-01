// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;

namespace XenoAtom.UI;

public partial class Window
{
    // The first key of a sequence such as Ctrl+K, S. The next one belongs to it.
    private KeyGesture? _firstKey;
    private bool _isFirstKeyOfProgram;

    // Whether a visual or a command has used the last key that went down. Then its text is for nobody.
    private bool _isKeyUsed;

    /// <summary>Gets or sets the views in this window whose content is apart from their tabs, or <see langword="null"/>. The one that somebody has used last is the last one.</summary>
    internal List<TabView>? TabsApart { get; set; }

    /// <summary>Finds what can be done now: the commands of the visual with the keyboard, of those around it, of the window, and of the application.</summary>
    /// <returns>The commands, the inner ones first. Those that are off are there too. What is behind a dialog is not.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public IReadOnlyList<Command> GetCommands()
    {
        var commands = new List<Command>();
        FindCommands((_, found) => commands.AddRange(found));
        return commands;
    }

    /// <summary>Finds the commands that a key can reach now, each time with the visual to which they belong. Those of the application come with <see langword="null"/>.</summary>
    internal void FindCommands(Action<Visual?, CommandCollection> found)
    {
        VerifyAccess();
        if (_place is not null)
        {
            (SystemWindow ?? this).FindCommands(IsSelfOrAround(SystemWindow?.KeySource) ? SystemWindow!.KeySource : this, found);
            return;
        }

        FindCommands(KeySource, found);
    }

    private void FindCommands(Visual source, Action<Visual?, CommandCollection> found)
    {
        using var route = new EventRoute(source, isKey: true);
        for (var i = 0; i < route.Count; i++)
        {
            if (route[i] is { Input.Commands: CommandCollection commands, IsEffectivelyEnabled: true } visual)
            {
                found(visual, commands);
            }
        }

        if (HasCommandsOfApplication(route) && Application?.OwnCommands is CommandCollection last)
        {
            found(null, last);
        }
    }

    // A dialog keeps all that is behind it.
    private bool HasCommandsOfApplication(EventRoute route) => !IsModal && route[route.Count - 1] is Window;

    /// <summary>
    /// Gets or sets the visual of another window to which a key goes on that nobody in this one wants, or <see langword="null"/>. So the commands there are found from a part that has its own
    /// window. A dialog there keeps the key away.
    /// </summary>
    internal Visual? PlaceOfKeys
    {
        get => field is { SystemWindow: { IsDialogOpen: false } window } && !ReferenceEquals(window, this) ? field : null;
        set;
    }

    private bool IsDialogOpen => ModalLayer is not null || GetModalWindow() is not null;

    /// <summary>Uses the second key of a sequence. Also when no command has it, it is not for the visual with the keyboard: the user meant a command.</summary>
    private void EndSequence(KeyGesture first, in KeyEvent e)
    {
        FieldHelper.Clear(ref _firstKey);
        if (KeyGesture.Find(e) is not { } pressed)
        {
            return;
        }

        var source = KeySource;
        var press = new KeyPress(source, Application!.KeyboardStyle, IsForText: false, e.IsRepeat, e.IsFromProgram);
        using var route = new EventRoute(source, isKey: true);
        for (var i = 0; i < route.Count; i++)
        {
            if (route[i] is { IsEffectivelyEnabled: true, Input.Commands: { } commands } && commands.Press(first, pressed, press) != KeyUse.None)
            {
                return;
            }
        }

        if (HasCommandsOfApplication(route))
        {
            Application.OwnCommands?.Press(first, pressed, press);
        }
    }
}
