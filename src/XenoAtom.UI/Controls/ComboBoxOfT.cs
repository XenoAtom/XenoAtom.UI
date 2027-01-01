// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>One choice out of very many, which somebody finds by writing a part of it. For any text there is the <see cref="ComboBox"/>.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <example>
/// <code>
/// var country = new State&lt;Country&gt;(countries[0]);
/// new ComboBox&lt;Country&gt;(country, static c => c.Name, countries) { Name = "Country" };
/// </code>
/// </example>
/// <remarks>
/// <para>
/// While somebody writes, the list has what fits, and the best one is the current row: Enter, Tab or a press takes it. Capitals and accents make no difference. The value changes only then, and
/// not with each letter.
/// </para>
/// <para>A text that fits nothing is an error. When somebody leaves the field with a text that is no choice, and with Escape, the value is back.</para>
/// <para>For a few choices a <see cref="Select{T}"/> needs no letters.</para>
/// </remarks>
public sealed partial class ComboBox<T> : ValueField<T>, IComboField
{
    private readonly ComboPart _part;
    private readonly Func<T, string?> _getText;
    private readonly Computed<int> _chosen;

    // The choice that is on its way to the value. Two can have the same text.
    private int _taken = -1;

    // What somebody had written when the keyboard went. Hot reload takes the keyboard away before it asks for the text.
    private string? _unfinished;

    /// <summary>Initializes a new instance of the <see cref="ComboBox{T}"/> class. Each choice has the text of its value.</summary>
    /// <param name="value">The value, such as a <see cref="State{T}"/>. A choice writes it.</param>
    /// <param name="choices">The values from which somebody can choose.</param>
    public ComboBox(Source<T> value, params ReadOnlySpan<T> choices) : this(value, static choice => choice as string ?? $"{choice}", choices)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ComboBox{T}"/> class.</summary>
    /// <param name="value">The value, such as a <see cref="State{T}"/>. A choice writes it.</param>
    /// <param name="getText">Gets the text of a choice.</param>
    /// <param name="choices">The values from which somebody can choose. <see cref="Choices"/> can have another list later, or one that changes.</param>
    /// <exception cref="ArgumentNullException"><paramref name="getText"/> is <see langword="null"/>.</exception>
    public ComboBox(Source<T> value, Func<T, string?> getText, params ReadOnlySpan<T> choices)
    {
        ArgumentNullException.ThrowIfNull(getText);
        _getText = getText;
        AddChild((_part = new ComboPart(this, this)).Button);
        _chosen = new Computed<int>(() => IndexOf(Value));
        Choices = choices.ToArray();
        this.Value(value);
    }

    /// <summary>Called when somebody has chosen another value with the pointer, with a key or with a screen reader, and not when the app sets it.</summary>
    [RoutedEvent]
    public partial event EventHandler<ChosenEventArgs<T>>? Chosen;

    /// <summary>Gets or sets the value. The field shows its text also when it is none of the choices.</summary>
    [Bindable]
    public partial T Value { get; set; } = default!;

    /// <summary>Gets or sets the values from which somebody can choose. The control follows a <see cref="BindableList{T}"/>, also while its list is open.</summary>
    [Bindable]
    public partial IReadOnlyList<T>? Choices { get; set; }

    /// <summary>Gets whether the list is open.</summary>
    [Bindable]
    public partial bool IsOpen { get; private set; }

    /// <summary>Gets the index of the choice with the value, or -1.</summary>
    public int ChosenIndex => _chosen.Value;

    /// <summary>Gets how many choices there are.</summary>
    public int ChoiceCount => Choices?.Count ?? 0;

    /// <inheritdoc/>
    private protected override Binding<T> ValueProperty => Bind.Value;

    /// <inheritdoc/>
    private protected override Visual? EndPart => _part?.Button;

    bool IComboField.IsOpen
    {
        get => IsOpen;
        set => IsOpen = value;
    }

    bool IComboField.TakesOnlyChoices => true;

    string IComboField.ValueText => Write(Value);

    /// <summary>Opens the list with all choices. It does nothing when it is open, without choices, or while nobody can write.</summary>
    /// <exception cref="InvalidOperationException">The control is not in a window, or this is not the UI thread.</exception>
    public void Open()
    {
        if (!IsOpen)
        {
            _part.Open();
        }
    }

    /// <summary>Closes the list, and nothing is chosen.</summary>
    /// <exception cref="InvalidOperationException">This is not the UI thread.</exception>
    public void Close() => _part.Close();

    /// <summary>Gets the text of a choice.</summary>
    /// <param name="index">The index of the choice.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentOutOfRangeException">There is no such choice.</exception>
    public string GetChoiceText(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, ChoiceCount);
        return Write(Choices![index]);
    }

    void IComboField.Choose(int index)
    {
        BeginEdit();
        CancelComposition();
        _taken = index;
        ReplaceText(GetChoiceText(index));
        Commit(isEnter: true);
        Raise(CellEditing.FinishedEvent);
    }

    void IComboField.GoBack() => BringBack();

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        _part.Describe(ref semantics);
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (_part.TryAct(request, out var isDone))
        {
            return isDone;
        }

        // A tool hears at once that its text is no choice.
        return request.Action == SemanticActions.SetValue ? _part.Find(request.Value ?? "") is >= 0 and var index && _part.Take(index) : base.OnAction(request);
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (_part.OnKey(ref e))
        {
            return;
        }

        if (e is { Key: Key.Escape, Modifiers: KeyModifiers.None } && BringBack())
        {
            e.IsHandled = true;
            return;
        }

        base.OnKeyDown(ref e);
    }

    /// <inheritdoc/>
    protected internal override void OnFocusLost()
    {
        _part.Close();
        base.OnFocusLost();
    }

    /// <inheritdoc/>
    protected internal override void OnFocusGot()
    {
        base.OnFocusGot();
        _unfinished = null;
    }

    /// <inheritdoc/>
    /// <remarks>The old field has brought its value back when it lost the keyboard. Somebody who was in the middle of a text goes on with it.</remarks>
    protected internal override void OnReloaded(Visual old)
    {
        base.OnReloaded(old);
        if (IsFocused && CanEdit && old is ComboBox<T> { _unfinished: { } text })
        {
            ReplaceText(text);
            Editor.Select(text.Length, new TextPosition(text.Length));
            TellText();
        }
    }

    /// <inheritdoc/>
    private protected override TextInputKind GetKind() => TextInputKind.Text;

    /// <inheritdoc/>
    private protected override string Write(T value) => _getText(value) ?? "";

    /// <inheritdoc/>
    private protected override bool TryRead(string text, [MaybeNullWhen(false)] out T value)
    {
        // The text of the value is compared without another string, because each new value comes here.
        if (text == Write(Value))
        {
            value = Value;
            return true;
        }

        var index = _part.Find(text);
        value = index >= 0 ? Choices![index] : default;
        return index >= 0;
    }

    /// <inheritdoc/>
    private protected override string GetInvalidText() => UIStrings.Of(this).NoSuchChoice;

    /// <inheritdoc/>
    /// <remarks>The value waits until somebody has chosen: on the way to "New York" nobody means "New".</remarks>
    private protected override void TellText() => IsValid = _part.OnText();

    /// <inheritdoc/>
    private protected override void TellUndone() => TellText();

    /// <inheritdoc/>
    private protected override void FinishText()
    {
        using var untracked = Run.Untracked();
        var (index, text, value) = (_taken, Editor.Text.ToString()!, Value);
        _taken = -1;
        if (index < 0 && text != Write(value))
        {
            index = _part.Find(text);
        }

        _unfinished = index < 0 && !IsFocused && text != Write(value) ? text : null;
        var isNew = index >= 0 && index < ChoiceCount && !EqualityComparer<T>.Default.Equals(Choices![index], value);
        if (isNew)
        {
            Take(Choices![index]);
        }

        // Whatever was written, now the text is the one of the value.
        IsValid = true;
        base.FinishText();
        if (isNew && HasListener(ChosenEvent))
        {
            Raise(ChosenEvent, new ChosenEventArgs<T>(Value));
        }
    }

    /// <summary>Writes the text of the value in the place of what somebody has begun.</summary>
    /// <returns>Whether it was another text.</returns>
    private bool BringBack()
    {
        using var untracked = Run.Untracked();
        var text = Write(Value);
        if (!CanEdit || (IsValid && text == Editor.Text.ToString()))
        {
            return false;
        }

        CancelComposition();
        ReplaceText(text);
        ForgetEdit();
        IsValid = true;
        return true;
    }

    private int IndexOf(T value)
    {
        if (Choices is { } choices)
        {
            for (var i = 0; i < choices.Count; i++)
            {
                if (EqualityComparer<T>.Default.Equals(choices[i], value))
                {
                    return i;
                }
            }
        }

        return -1;
    }
}
