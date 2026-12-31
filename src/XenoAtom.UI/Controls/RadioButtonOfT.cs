// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>One of the choices of a <see cref="RadioGroup{T}"/>.</summary>
/// <typeparam name="T">The type of the value. It is the one of the group.</typeparam>
public sealed partial class RadioButton<T> : RadioButton
{
    /// <summary>Initializes a new instance of the <see cref="RadioButton{T}"/> class.</summary>
    /// <param name="value">The value that the group has while this button is chosen.</param>
    /// <param name="content">The label. It can be pressed too.</param>
    public RadioButton(T value, Visual content) => (Value, Content) = (value, content);

    /// <summary>Initializes a new instance of the <see cref="RadioButton{T}"/> class.</summary>
    /// <param name="value">The value that the group has while this button is chosen.</param>
    /// <param name="text">The label.</param>
    /// <param name="description">A quiet line below the label that says more.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> or <paramref name="description"/> is <see langword="null"/>.</exception>
    public RadioButton(T value, string text, string description) => (Value, Content) = (value, new DescribedText(text, description));

    /// <summary>Gets or sets the value that the group has while this button is chosen.</summary>
    [Bindable]
    public partial T Value { get; set; }

    /// <inheritdoc/>
    public override bool IsOn => RadioGroup is RadioGroup<T> group && EqualityComparer<T>.Default.Equals(group.Value, Value);

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        base.OnAttached();
        var visual = PlaceParent;
        while (visual is not null and not Controls.RadioGroup)
        {
            visual = visual.PlaceParent;
        }

        if (visual is not null and not RadioGroup<T>)
        {
            throw new InvalidOperationException($"{this} has a value of the type {typeof(T)}, and {visual} has values of another type.");
        }

        RadioGroup = visual as RadioGroup<T>;
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        base.OnDetached();
        RadioGroup = null;
    }

    /// <inheritdoc/>
    protected override void OnPress()
    {
        if (RadioGroup is RadioGroup<T> group && !IsChosen())
        {
            group.Choose(Value);
        }
    }
}
