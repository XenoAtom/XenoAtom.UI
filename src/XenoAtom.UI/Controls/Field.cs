// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A label, a control, and below it a help text or what is wrong. In a <see cref="Form"/> all labels have one width.</summary>
/// <remarks>
/// <para>
/// A screen reader and a test see one thing: the control, with the label as its name, and with the help and the error. A control that has a text of its own, such as a check
/// box, and several controls together keep their names and are in a group with the name of the label.
/// </para>
/// <para>
/// The error of a <see cref="TextField"/>, such as the one of <see cref="TextBox.Validate"/>, and the one of a <see cref="TextArea"/> is shown without any code. It takes the place of the help text, so a form with
/// help texts does not move.
/// </para>
/// <para>
/// With <see cref="IsRequired"/> the control needs a value. An empty field is quiet while it is new: it shows an error only after somebody has left it, or has deleted what was there. What waits is
/// also the error of a check, so nobody reads after the first letter that this is no address. <see cref="Form.Check"/> shows all errors at once.
/// </para>
/// <code>
/// new Field("Port", TextBox.For&lt;int>().Value(port).Validate(IsPort)) { Help = "The server listens here" }
/// </code>
/// </remarks>
public partial class Field : Control
{
    private readonly TextBlock _label;
    private readonly TextBlock _note;
    private Visual? _content;
    private Visual? _action;
    private Form? _form;

    // The last error and the last help text that have quoted a password. They stay secrets when the password is another one already.
    private string? _secretError;
    private string? _secretHelp;

    /// <summary>Initializes a new instance of the <see cref="Field"/> class.</summary>
    public Field()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        AddChild(_label = new TextBlock().Text(() => IsRequired && Label is { Length: > 0 } label ? $"{label}\u00A0*" : Label));
        AddChild(_note = new TextBlock { Kind = TextKind.BodySmall }.Text(GetNote));
    }

    /// <summary>Initializes a new instance of the <see cref="Field"/> class.</summary>
    /// <param name="label">What the control is for, in a word or two.</param>
    /// <param name="content">The control.</param>
    public Field(string? label, Visual content) : this() => (Label, Content) = (label, content);

    /// <summary>Gets or sets what the control is for, in a word or two.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Label { get; set; }

    /// <summary>Gets or sets what helps to fill it in, or <see langword="null"/>.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Help { get; set; }

    /// <summary>Gets or sets what is wrong, or <see langword="null"/>. It is for a control that does not know it itself, as a field for text does.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Error { get; set; }

    /// <summary>Gets or sets whether the control needs a value. The label gets a star, and a screen reader says it.</summary>
    /// <remarks>
    /// A text with only spaces is no value, a choice needs one of its choices, and a check box has to be on. A control that always has a value, such as a slider, is never empty. Several controls
    /// in one field get the star only: say with <see cref="Error"/> what is missing in them. What <see cref="TextBox.Validate"/> says about an empty text takes the place of <see cref="UIStrings.Required"/>.
    /// </remarks>
    [Bindable]
    public partial bool IsRequired { get; set; }

    /// <summary>Gets or sets the control. It fills the rest of the line, unless it has a width or an alignment.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Content
    {
        get => _content;
        set => Replace(ref _content, value, 2);
    }

    /// <summary>Gets or sets what somebody can do with the value, such as a button that brings the default back. It stands beside the control, and comes after it with Tab.</summary>
    /// <remarks>It is no part of the control: the label, the help and the error belong to the <see cref="Content"/> alone. While it is not visible, the control has its room.</remarks>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Action
    {
        get => _action;
        set => Replace(ref _action, value, _content is null ? 2 : 3);
    }

    /// <summary>Gets what is wrong, as it is shown: the <see cref="Error"/>, or the one that the control has found itself.</summary>
    /// <remarks>It is <see langword="null"/> while it is too early for an error, see <see cref="IsRequired"/>.</remarks>
    public string? ShownError => Error ?? (Control is not { } control ? null : control is IHasError known ? known.Error : GetShownError(control, null));

    /// <summary>Gets the visual with the <see cref="Label"/>. A renderer gives it its place and draws it.</summary>
    public Visual LabelPart => _label;

    /// <summary>Gets the visual with the <see cref="ShownError"/>, or else with the <see cref="Help"/>. A renderer gives it its place and draws it.</summary>
    public Visual NotePart => _note;

    /// <summary>Gets the control itself when a structure such as an <see cref="If"/> has it.</summary>
    internal Visual? Control
    {
        get
        {
            // Who asks hears of another control.
            _ = Children;
            var visual = _content;
            while (visual is Structure)
            {
                visual = visual.Children is [var only] ? only : null;
            }

            return visual;
        }
    }

    /// <summary>Gets whether a text of this field quotes a password in it, or has quoted one while the field had the text. No tool tells it then.</summary>
    internal bool IsQuotingSecret(string? text)
    {
        // Both are looked at each time: when somebody asks for the other one, the password can have changed.
        Look(Error, ref _secretError);
        Look(Help, ref _secretHelp);
        return text is not null && (text == _secretError || text == _secretHelp || Quotes(Content, text));

        void Look(string? shown, ref string? secret)
        {
            if (shown is not null && shown != secret && Quotes(Content, shown))
            {
                secret = shown;
            }
        }

        static bool Quotes(Visual? visual, string text)
        {
            if (visual is null || visual.IsQuotedIn(text))
            {
                return visual is not null;
            }

            foreach (var child in visual.PlacedChildren)
            {
                if (Quotes(child, text))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Gets or sets the width that the label needs. The form keeps the largest one.</summary>
    internal double LabelWidth { get; set; }

    /// <summary>Gets or sets whether the form gives its label room. It does not while the field is hidden.</summary>
    internal bool IsCounted { get; set; }

    /// <inheritdoc/>
    /// <remarks>A click on the label goes to the control.</remarks>
    protected internal override bool IsPointerTarget => true;

    /// <summary>For a renderer: tells how much room the label needs, and gets the width of all labels of the form.</summary>
    /// <param name="width">The width of this label.</param>
    /// <returns>The width of the widest label in the <see cref="Form"/>, or <paramref name="width"/> without one.</returns>
    public double GetLabelColumn(double width) => _form is { } form ? form.Share(this, width) : width;

    /// <summary>Finds the field to whose control a visual belongs.</summary>
    internal static Field? FindAround(Visual control)
    {
        var around = control.Parent;
        while (around is Structure or { IsMadeByRenderer: true })
        {
            around = around.Parent;
        }

        return around is Field field && ReferenceEquals(field.Control, control) ? field : null;
    }

    // ---- What is required

    // Whether the control was empty when the field looked the last time. When it is another way now, the app has done it. It is not bindable: no log tells whether there is a password.
    private bool _wasEmpty = true;

    // Whether somebody has had the chance to fill it in, since the app has emptied it.
    private bool _isTried;

    // Somebody has left it with a press that is not up yet.
    private bool _isLeft;

    /// <summary>Gets or sets a number that changes with what <see cref="IsNew"/> knows.</summary>
    [Bindable]
    private partial int TriedVersion { get; set; }

    /// <summary>Gets what is wrong, also while it is too early to show it.</summary>
    internal string? Problem => Error ?? (Control as IHasError)?.Problem ?? (IsRequired && HasNoValue ? UIStrings.Of(this).Required : null);

    /// <summary>Gets whether somebody can do something about the control now.</summary>
    internal bool CanSolve
    {
        get
        {
            for (var visual = Control; visual is not null && !ReferenceEquals(visual, this); visual = visual.Parent)
            {
                if (!visual.IsVisible || !visual.IsEnabled)
                {
                    return false;
                }
            }

            return true;
        }
    }

    private bool HasNoValue => Control is ICanBeEmpty { HasNoValue: true };

    /// <summary>Gets whether it is too early for an error. A field that the app has just filled is not new, because a wrong value of a file is an error at once, and one that the app has emptied is.</summary>
    private bool IsNew
    {
        get
        {
            _ = TriedVersion;
            return HasNoValue is var isEmpty && isEmpty == _wasEmpty ? !_isTried : isEmpty;
        }
    }

    /// <summary>Finds the field in which a control is, when it needs a value there.</summary>
    internal static Field? FindRequired(Visual control) => FindAround(control) is { IsRequired: true } field ? field : null;

    /// <summary>Gets what a control shows of what is wrong with it.</summary>
    /// <param name="control">The control.</param>
    /// <param name="problem">What it has found itself.</param>
    internal static string? GetShownError(Visual control, string? problem)
    {
        if (FindRequired(control) is not { } field)
        {
            return problem;
        }

        if (!field.IsNew)
        {
            return problem ?? (field.HasNoValue ? UIStrings.Of(field).Required : null);
        }

        // It can quote the password of now, and be shown when there is another one. The control has to see it in time to know it then.
        _ = problem is not null && control.IsQuotedIn(problem);
        return null;
    }

    /// <summary>Gets whether somebody has left nothing of a text.</summary>
    internal static bool HasOnlySpaces<T>(T text) where T : ICharacterSource
    {
        Span<char> part = stackalloc char[32];
        for (var i = 0; i < text.Length; i += part.Length)
        {
            var next = part[..Math.Min(part.Length, text.Length - i)];
            text.CopyTo(i, next);
            if (!next.IsWhiteSpace())
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Called when somebody has changed the value.</summary>
    /// <param name="isDeleted">Whether nothing is left of it. When the control is empty nevertheless, the app has answered with it.</param>
    internal void OnEdited(bool isDeleted)
    {
        using var untracked = Run.Untracked();
        var isEmpty = HasNoValue;
        if (isEmpty != _wasEmpty)
        {
            SetState(isEmpty, isEmpty ? isDeleted : _isTried);
        }
    }

    /// <summary>Called when somebody has finished here.</summary>
    internal void OnLeft()
    {
        if (IsLeaving || SystemWindow is not { } window)
        {
            return;
        }

        // What the app has changed on the way out, such as in Committed, nobody has left like this.
        using var untracked = Run.Untracked();
        if (TakeChange() || _isLeft)
        {
            return;
        }

        // An error can make the form longer. What is pressed would go away below the pointer, and the click would be lost.
        _isLeft = true;
        window.AfterPress(() =>
        {
            using var untracked = Run.Untracked();
            TakeChange();
            if (_isLeft && !IsLeaving && SystemWindow is not null)
            {
                SetState(_wasEmpty, isTried: true);
            }

            _isLeft = false;
        });
    }

    /// <summary>Shows what is wrong from now on.</summary>
    internal void ShowProblem() => SetState(HasNoValue, isTried: true);

    /// <summary>Makes it a new one: without a value it is quiet.</summary>
    internal void BeginNew()
    {
        _isLeft = false;
        SetState(wasEmpty: true, isTried: false);
    }

    /// <inheritdoc/>
    internal override void OnFocusLeft(Visual? next)
    {
        // What opens from the control belongs to it.
        if (Bind.IsRequired.Peek() && !IsSelfOrAround(next))
        {
            OnLeft();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        if (old is Field field)
        {
            SetState(field._wasEmpty, field._isTried);
        }
    }

    /// <summary>Takes what the app has filled or emptied until now. <see cref="IsNew"/> knows it already, so nobody has to hear of this.</summary>
    /// <returns>Whether there was something.</returns>
    private bool TakeChange()
    {
        var isEmpty = HasNoValue;
        if (isEmpty == _wasEmpty)
        {
            return false;
        }

        (_wasEmpty, _isTried, _isLeft) = (isEmpty, !isEmpty, false);
        return true;
    }

    private void SetState(bool wasEmpty, bool isTried)
    {
        if ((wasEmpty, isTried) != (_wasEmpty, _isTried))
        {
            (_wasEmpty, _isTried) = (wasEmpty, isTried);
            TriedVersion = Bind.TriedVersion.Peek() + 1;
        }
    }

    private void Replace(ref Visual? place, Visual? value, int index)
    {
        if (ReferenceEquals(value, place))
        {
            return;
        }

        if (place is { } old)
        {
            // Code of the app that runs because of it sees that it is gone.
            place = null;
            RemoveChild(old);
        }

        if (value is not null)
        {
            InsertChild(index, value);
            place = value;
        }
    }

    private string? GetNote()
    {
        // This runs again when a password in the field changes, so the field knows in time what quotes it.
        var note = ShownError ?? Help;
        _ = IsQuotingSecret(note);
        if (IsRequired)
        {
            // It also runs again when the app fills or empties the control, so the next change is one of its own.
            TakeChange();
        }

        return note;
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetField(this);
    }

    /// <summary>The note can quote a password, such as an error that says what is wrong with it.</summary>
    internal override bool IsSecretPart(Visual part)
        => ReferenceEquals(part, _note) && IsQuotingSecret(ShownError ?? Help);

    /// <inheritdoc/>
    protected internal override void OnPointerClicked(ref PointerEvent e)
    {
        if (RectF64.FromSize(_label.Position.X, _label.Position.Y, _label.Size.Width, _label.Size.Height).Contains(e.GetPosition(this)))
        {
            e.IsHandled = Control?.Focus() == true;
        }
    }

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        for (var around = Parent; around is not null && _form is null; around = around.Parent)
        {
            _form = around as Form;
        }

        _form?.AddField(this);

        // A dialog can open again with the same form.
        BeginNew();
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        _form?.RemoveField(this);
        _form = null;
    }
}
