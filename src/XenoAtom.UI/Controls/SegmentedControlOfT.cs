// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>One choice out of two to five, all visible beside each other.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <remarks>
/// <code>
/// new SegmentedControl&lt;Density&gt;(density, Density.Compact, Density.Regular, Density.Touch);
/// new SegmentedControl&lt;View&gt;(view, static view =&gt; new Icon(view == View.List ? Icons.List : Icons.Grid).Name($"{view}"), View.List, View.Grid);
/// </code>
/// </remarks>
public sealed partial class SegmentedControl<T> : SegmentedControl
{
    private readonly T[] _choices;

    /// <summary>Initializes a new instance of the <see cref="SegmentedControl{T}"/> class. Each segment has the text of its value.</summary>
    /// <param name="value">The value, such as a <see cref="State{T}"/>. A choice writes it.</param>
    /// <param name="choices">The values from which somebody can choose.</param>
    public SegmentedControl(Source<T> value, params ReadOnlySpan<T> choices) : this(value, static choice => $"{choice}", choices)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="SegmentedControl{T}"/> class.</summary>
    /// <param name="value">The value, such as a <see cref="State{T}"/>. A choice writes it.</param>
    /// <param name="show">Makes what is on the segment of a choice: a text, or an <see cref="Icon"/> with a <see cref="Visual.Name"/>. It is called once for each.</param>
    /// <param name="choices">The values from which somebody can choose.</param>
    /// <exception cref="ArgumentNullException"><paramref name="show"/> is <see langword="null"/>, or returns it.</exception>
    public SegmentedControl(Source<T> value, Func<T, Visual> show, params ReadOnlySpan<T> choices)
    {
        ArgumentNullException.ThrowIfNull(show);
        _choices = choices.ToArray();
        foreach (var choice in _choices)
        {
            AddSegment(show(choice));
        }

        this.Value(value);
    }

    /// <summary>Gets or sets the value. When it is none of the choices, none is chosen.</summary>
    [Bindable]
    public partial T Value { get; set; } = default!;

    /// <inheritdoc/>
    public override int ChosenIndex => Array.IndexOf(_choices, Value);

    private protected override void WriteValue(int index) => Write(_choices[index]);

    private protected override void TakeValue(ChoiceControl old)
    {
        if (old is SegmentedControl<T> control)
        {
            Write(control.Value);
        }
    }

    private void Write(T value)
    {
        if (((Binding)Bind.Value).CanBeWritten())
        {
            Value = value;
        }
    }
}
