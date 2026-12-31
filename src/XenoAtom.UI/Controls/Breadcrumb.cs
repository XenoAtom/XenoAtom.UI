// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Shows where somebody is, with all places around: the folders of a path. The places are of a type of the app, see <see cref="Breadcrumb{T}"/>. <see cref="Skin.GetBreadcrumb"/> draws it.</summary>
public abstract partial class Breadcrumb : Control
{
    private readonly BreadcrumbRow _row;
    private readonly Menu _menu = new();
    private (TextBox Field, State<string> Text)? _edit;

    // Why the app could not go to a path, and this path. For another text it says nothing.
    private readonly State<(string Path, string Reason)?> _refused = new(null);

    // How often somebody has gone to a path. Only the last answer counts.
    private int _goes;

    private protected Breadcrumb()
    {
        FocusScope = FocusScope.Group;
        AddChild(_row = new BreadcrumbRow(new BreadcrumbPart(this, isMore: true)));
    }

    /// <summary>Gets the visual with the parts. A renderer gives it its place and draws it while there is no <see cref="Editor"/>.</summary>
    public Visual ItemsPart => _row;

    /// <summary>Gets the field in which somebody writes a path, or <see langword="null"/>. A renderer gives it the place of the parts.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial Visual? Editor { get; private set; }

    /// <summary>Gets whether somebody writes a path now.</summary>
    public bool IsEditing => Editor is not null;

    /// <summary>Gets whether some parts have no room, and are in a menu. A binding can read this.</summary>
    public bool HasMore => _row.ShowsMore;

    /// <summary>Gets the parts, from the outer one to where somebody is.</summary>
    internal ReadOnlySpan<BreadcrumbPart> Parts => _row.Parts;

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <summary>Gets whether somebody can write a path.</summary>
    private protected abstract bool CanEdit { get; }

    /// <summary>Lets the user write a path in the place of the parts. Enter goes there. Escape and a press outside show the parts again.</summary>
    /// <returns>Whether it is possible. The app has to say how to go to a path.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool BeginEdit()
    {
        VerifyAccess();
        if (_edit is not null || !CanEdit || !IsEffectivelyEnabled || SystemWindow is null)
        {
            return _edit is not null;
        }

        using var untracked = Run.Untracked();
        var text = new State<string>(GetPathText());
        _refused.Value = null;
        var field = new TextBox { InputKind = TextInputKind.Text }.Name(() => UIStrings.Of(this).Path).Text(text).Validate(path => _refused.Value is { } refused && refused.Path == path ? refused.Reason : null);
        _edit = (field, text);
        AddChild(field);
        Editor = field;
        field.Focus();
        field.SelectAll();
        return true;
    }

    /// <inheritdoc/>
    internal override bool ShowsChild(Visual child) => !ReferenceEquals(child, _row) || Editor is null;

    /// <summary>Gets the text of a part.</summary>
    internal abstract string? GetText(BreadcrumbPart part);

    /// <summary>Gets the icon of a part.</summary>
    internal abstract IconData? GetIcon(BreadcrumbPart part);

    /// <summary>Somebody goes to a part.</summary>
    private protected abstract void Choose(BreadcrumbPart part);

    /// <summary>Gets the text in which somebody writes another path.</summary>
    private protected abstract string GetPathText();

    /// <summary>Goes to a path.</summary>
    /// <returns>Why this is not possible, or <see langword="null"/>.</returns>
    private protected abstract Task<string?> GoAsync(string path);

    /// <summary>Has as many parts as there are places.</summary>
    private protected void SetCount(int count)
    {
        while (_row.Parts.Length < count)
        {
            _row.Add(CreatePart());
        }

        while (_row.Parts is [.., var last] parts && parts.Length > count)
        {
            if (last.IsFocused && count > 0)
            {
                // Who goes out with the keys goes on from there.
                parts[count - 1].Focus();
            }

            _row.Remove(last);
        }

        for (var i = 0; i < count; i++)
        {
            (_row.Parts[i].IsFirst, _row.Parts[i].IsLast) = (i == 0, i == count - 1);
        }
    }

    private protected virtual BreadcrumbPart CreatePart() => new(this, isMore: false);

    /// <summary>A part was pressed.</summary>
    internal void Press(BreadcrumbPart part)
    {
        if (!part.IsMore)
        {
            Choose(part);
            return;
        }

        _menu.Clear();
        foreach (var hidden in _row.Parts)
        {
            if (!hidden.IsEffectivelyVisible)
            {
                // The nearest one is the first, as in the menu of a button that goes back.
                var item = new MenuItem(GetText(hidden) ?? "", () => Choose(hidden)) { Icon = GetIcon(hidden) };
                _menu.Add(item);
            }
        }

        _menu.Open(part);
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetBreadcrumb(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Navigation;

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        base.OnDetached();
        EndEdit(takesKeyboard: false);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        // The parts take their own presses, so this one is beside them.
        if (e.Button == PointerButton.Left && _edit is null && CanEdit)
        {
            e.IsHandled = BeginEdit();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (e.Modifiers != KeyModifiers.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.F2 when _edit is null:
                e.IsHandled = BeginEdit();
                break;
            case Key.Enter when _edit is { } edit:
                e.IsHandled = true;
                if (!e.IsRepeat)
                {
                    GoTo(edit.Field, edit.Text.Value);
                }

                break;
            case Key.Escape when _edit is not null:
                e.IsHandled = true;
                EndEdit(takesKeyboard: true);
                break;
        }
    }

    /// <inheritdoc/>
    internal override void OnFocusLeft(Visual? next)
    {
        // A menu of the field can have the keyboard now.
        if (_edit is { } edit && !(next is not null && edit.Field.IsSelfOrAround(next)))
        {
            EndEdit(takesKeyboard: false);
        }
    }

    // An error of the app is one of its handler, as with each press of a button.
    private async void GoTo(TextBox field, string path)
    {
        var go = ++_goes;
        var reason = await GoAsync(path);
        if (go != _goes || _edit is not { } edit || !ReferenceEquals(edit.Field, field))
        {
            // Nobody waits for it any more.
            return;
        }

        if (reason is null)
        {
            EndEdit(takesKeyboard: true);
        }
        else
        {
            _refused.Value = (path, reason);
        }
    }

    private void EndEdit(bool takesKeyboard)
    {
        if (_edit is not { } edit)
        {
            return;
        }

        using var untracked = Run.Untracked();
        _edit = null;
        Editor = null;
        if (takesKeyboard && _row.Parts is [.., var last])
        {
            last.Focus();
        }

        RemoveChild(edit.Field);
    }
}
