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

    public ToastPanel(string text, Command? action, bool isSecret)
    {
        _isSecret = isSecret;
        HorizontalAlignment = HorizontalAlignment.Center;
        var row = new HStack(new TextBlock(text) { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 420 }) { Spacing = 12, MinHeight = 28 };
        if (action is not null)
        {
            var button = new Button(action) { Kind = ButtonKind.Quiet };
            button.Clicked += (_, _) => Ended?.Invoke();
            row.Add(button);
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
}
