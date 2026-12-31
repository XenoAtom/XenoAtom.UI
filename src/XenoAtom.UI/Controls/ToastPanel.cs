// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>One message of <see cref="Toast"/>.</summary>
internal sealed partial class ToastPanel : Visual
{
    // More than these nobody reads. The older ones come back when there is room.
    private const int MaxShown = 3;

    private readonly bool _isSecret;
    private readonly HStack _row;
    private readonly Visual _content;
    private readonly Command? _action;

    // Whether the command that runs now was meant for this message.
    private bool _isMeant;

    /// <param name="content">What it says.</param>
    /// <param name="action">The command of its button, or <see langword="null"/>.</param>
    /// <param name="keys">The keys that do the same as the command, or <see langword="null"/>.</param>
    /// <param name="isSecret">Whether it belongs to a visual that is a secret.</param>
    public ToastPanel(Visual content, Command? action, string? keys, bool isSecret)
    {
        _isSecret = isSecret;
        HorizontalAlignment = HorizontalAlignment.End;
        _content = content;
        _row = new HStack(content) { Spacing = 12, MinHeight = 28 };
        if (content.VerticalAlignment == VerticalAlignment.Auto)
        {
            content.VerticalAlignment = VerticalAlignment.Center;
        }

        if (action is not null)
        {
            _action = action;
            _row.Add(CreateButton(action, keys));
        }

        SetOnlyChild(new FloatPlate(_row) { Padding = new InsetsF64(14, 4, action is null ? 14 : 6, 4), HasOwnShadow = true });
    }

    /// <summary>Gets or sets what is called when its command has run, or for Escape.</summary>
    public Action? Ended { get; set; }

    /// <summary>Gets or sets what is called when it has left the window, also when the window has closed.</summary>
    public Action? Left { get; set; }

    /// <summary>Gets whether it is one of the newest messages, or the one that the user uses now.</summary>
    public bool IsAmongNewest()
    {
        if (Parent is not { } stack)
        {
            return false;
        }

        var newer = 0;
        for (var i = stack.PlacedChildren.Length - 1; i >= 0 && !ReferenceEquals(stack.PlacedChildren[i], this); i--)
        {
            newer += stack.PlacedChildren[i].IsVisible ? 1 : 0;
        }

        return newer < MaxShown || IsHovered || IsSelfOrAround(SystemWindow?.FocusedVisual);
    }

    protected override void OnAttached()
    {
        if (_action is { } action)
        {
            action.IsBeginning += OnBeginning;
            action.HasBegun += OnBegun;
        }
    }

    protected override void OnDetached()
    {
        if (_action is { } action)
        {
            action.IsBeginning -= OnBeginning;
            action.HasBegun -= OnBegun;
        }

        // The app can use it again.
        _row.Remove(_content);

        Left?.Invoke();
    }

    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        // A key in a menu that stands at something in the message comes here too, and closes only the menu.
        if (e.Key == Key.Escape && e.Modifiers == KeyModifiers.None && Window.IsInPlace(this, SystemWindow!.FocusedVisual))
        {
            e.IsHandled = true;
            Ended?.Invoke();
        }
    }

    protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.States, semantics.IsSecret) = (Role.Status, SemanticStates.Live, _isSecret);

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

        return button;
    }

    // The button of a message means this message, and so do the keys of the command in it. Everywhere else they mean the newest one of the window.
    private void OnBeginning(Visual? source)
        => _isMeant = (source is null || ReferenceEquals(source.SystemWindow, SystemWindow)) && ReferenceEquals(Toast.FindPanel(source) is { } around && ReferenceEquals(around._action, _action) ? around : FindNewest(), this);

    private void OnBegun()
    {
        if (_isMeant)
        {
            _isMeant = false;
            Ended?.Invoke();
        }
    }

    private ToastPanel? FindNewest()
    {
        var panels = Parent!.Children;
        for (var i = panels.Length - 1; i >= 0; i--)
        {
            if (panels[i] is ToastPanel panel && ReferenceEquals(panel._action, _action))
            {
                return panel;
            }
        }

        return null;
    }
}
