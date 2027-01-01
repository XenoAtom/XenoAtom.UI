// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>One choice out of many. Closed, it is a button with the chosen text. Open, its list lies over it.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <example>
/// <code>
/// var rate = new State&lt;int&gt;(48000);
/// new Select&lt;int&gt;(rate, static rate => $"{rate / 1000.0} kHz", 44100, 48000, 96000) { Name = "Sample rate" };
/// </code>
/// </example>
/// <remarks>For two to five short words, a <see cref="SegmentedControl{T}"/> shows them all at once.</remarks>
public sealed partial class Select<T> : Select
{
    private readonly Func<T, string?> _getText;
    private readonly Computed<int> _chosen;
    private T? _kept;
    private bool _hasKept;

    /// <summary>Initializes a new instance of the <see cref="Select{T}"/> class. Each choice has the text of its value.</summary>
    /// <param name="value">The value, such as a <see cref="State{T}"/>. A choice writes it.</param>
    /// <param name="choices">The values from which somebody can choose.</param>
    public Select(Source<T> value, params ReadOnlySpan<T> choices) : this(value, static choice => choice as string ?? $"{choice}", choices)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="Select{T}"/> class.</summary>
    /// <param name="value">The value, such as a <see cref="State{T}"/>. A choice writes it.</param>
    /// <param name="getText">Gets the text of a choice.</param>
    /// <param name="choices">The values from which somebody can choose. <see cref="Choices"/> can have another list later, or one that changes.</param>
    /// <exception cref="ArgumentNullException"><paramref name="getText"/> is <see langword="null"/>.</exception>
    public Select(Source<T> value, Func<T, string?> getText, params ReadOnlySpan<T> choices)
    {
        ArgumentNullException.ThrowIfNull(getText);
        _getText = getText;
        _chosen = new Computed<int>(() => IndexOf(Value));
        Choices = choices.ToArray();
        this.Value(value);
    }

    /// <summary>Called when somebody has chosen another value with the pointer, with a key or with a screen reader, and not when the app sets it.</summary>
    [RoutedEvent]
    public partial event EventHandler<ChosenEventArgs<T>>? Chosen;

    /// <summary>Gets or sets the value. When it is none of the choices, none is chosen.</summary>
    [Bindable]
    public partial T Value { get; set; } = default!;

    /// <summary>Gets or sets the values from which somebody can choose. The control follows a <see cref="BindableList{T}"/>, also while its list is open.</summary>
    [Bindable]
    public partial IReadOnlyList<T>? Choices { get; set; }

    /// <summary>Gets or sets what decides whether a value can be chosen now. The others are shown as disabled. By default all can.</summary>
    [Bindable]
    public partial Func<T, bool>? Filter { get; set; }

    /// <inheritdoc/>
    public override int ChosenIndex => _chosen.Value;

    /// <inheritdoc/>
    public override int ChoiceCount => Choices?.Count ?? 0;

    /// <inheritdoc/>
    public override string GetChoiceText(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, ChoiceCount);
        return _getText(Choices![index]) ?? "";
    }

    internal override bool CanChoose(int index) => Choices is { } choices && (uint)index < (uint)choices.Count && Filter?.Invoke(choices[index]) != false;

    internal override void KeepChoice(int index)
    {
        if (index >= 0)
        {
            (_kept, _hasKept) = (Choices![index], true);
            return;
        }

        FieldHelper.Clear(ref _kept);
        _hasKept = false;
    }

    internal override int FindKept(int current)
        => _hasKept && Choices is { } choices && (uint)current < (uint)choices.Count && EqualityComparer<T>.Default.Equals(choices[current], _kept) ? current : _hasKept ? IndexOf(_kept!) : -1;

    private protected override bool HasValue(int index)
    {
        using var untracked = Run.Untracked();
        return EqualityComparer<T>.Default.Equals(Choices![index], Value);
    }

    private protected override void TakeChoice(int index)
    {
        var choice = Choices![index];
        Write(choice);
        if (HasListener(ChosenEvent))
        {
            Raise(ChosenEvent, new ChosenEventArgs<T>(choice));
        }
    }

    private protected override void TakeValue(ChoiceControl old)
    {
        if (old is Select<T> control)
        {
            Write(control.Value);
        }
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

    private void Write(T value)
    {
        if (Bind.Value.CanWrite)
        {
            Value = value;
        }
    }
}
