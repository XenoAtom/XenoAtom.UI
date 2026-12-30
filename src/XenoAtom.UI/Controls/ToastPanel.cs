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
    private readonly HStack _row;
    private readonly Visual _content;
    private readonly Command? _action;
    private readonly Button? _button;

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
            _row.Add(_button = CreateButton(action, keys));
        }

        SetOnlyChild(new FloatPlate(_row) { Padding = new InsetsF64(14, 4, action is null ? 14 : 6, 4), HasOwnShadow = true });
    }

    /// <summary>Gets or sets what is called when its command has run, or for Escape.</summary>
    public Action? Ended { get; set; }

    /// <summary>Gets or sets what is called when it has left the window, also when the window has closed.</summary>
    public Action? Left { get; set; }

    /// <summary>Lets the content go, so the app can use it again.</summary>
    public void Release() => _row.Remove(_content);

    protected override void OnAttached()
    {
        if (_action is { } action)
        {
            action.HasRun += OnRun;
        }
    }

    protected override void OnDetached()
    {
        if (_action is { } action)
        {
            action.HasRun -= OnRun;
        }

        Left?.Invoke();
    }

    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (e.Key == Key.Escape && e.Modifiers == KeyModifiers.None)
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

    private void OnRun(Visual? source)
    {
        // Its keys, or a menu, mean the newest message that offers it. The button of another message means that one.
        if (ReferenceEquals(source, _button) || (Toast.FindPanel(source) is null && IsNewest()))
        {
            Ended?.Invoke();
        }
    }

    private bool IsNewest()
    {
        var panels = Parent!.Children;
        for (var i = panels.Length - 1; i >= 0; i--)
        {
            if (panels[i] is ToastPanel panel && ReferenceEquals(panel._action, _action))
            {
                return ReferenceEquals(panel, this);
            }
        }

        return false;
    }
}
