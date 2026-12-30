// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>One message of <see cref="Toast"/>.</summary>
internal sealed class ToastPanel : Visual
{
    private readonly bool _isSecret;

    /// <param name="content">What it says.</param>
    /// <param name="action">The command of its button, or <see langword="null"/>.</param>
    /// <param name="keys">The keys that do the same as the command, or <see langword="null"/>.</param>
    /// <param name="isSecret">Whether it belongs to a visual that is a secret.</param>
    public ToastPanel(Visual content, Command? action, string? keys, bool isSecret)
    {
        _isSecret = isSecret;
        HorizontalAlignment = HorizontalAlignment.End;
        if (content.VerticalAlignment == VerticalAlignment.Auto)
        {
            content.VerticalAlignment = VerticalAlignment.Center;
        }

        var row = new HStack(content) { Spacing = 12, MinHeight = 28 };
        if (action is not null)
        {
            row.Add(CreateButton(action, keys));
        }

        SetOnlyChild(new FloatPlate(row) { Padding = new InsetsF64(14, 4, action is null ? 14 : 6, 4), HasOwnShadow = true });
    }

    /// <summary>Gets or sets what is called when the button was pressed, or Escape.</summary>
    public Action? Ended { get; set; }

    /// <summary>Gets or sets what is called when it has left the window, also when the window has closed.</summary>
    public Action? Left { get; set; }

    protected override void OnDetached() => Left?.Invoke();

    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (e.Key == Key.Escape && e.Modifiers == KeyModifiers.None)
        {
            e.IsHandled = true;
            Ended?.Invoke();
        }
    }

    protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.IsSecret) = (Role.Status, _isSecret);

    private Button CreateButton(Command action, string? keys)
    {
        var button = new Button(action) { Kind = ButtonKind.Quiet };
        if (keys is not null)
        {
            ((HStack)button.Content!).Add(new TextBlock(keys) { Kind = TextKind.Caption, Color = ThemeColor.InkFaint, VerticalAlignment = VerticalAlignment.Center });

            // The keys are no part of its name.
            button.Name(() => action.Text);
            if (action.Description is null)
            {
                // Its hint would say the same again.
                button.Tooltip((string?)null);
            }
        }

        button.Clicked += (_, _) => Ended?.Invoke();
        return button;
    }
}
