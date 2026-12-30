// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>One choice out of a few, when each needs a word of explanation.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <remarks>
/// <code>
/// new RadioGroup&lt;Update&gt;(update,
///     new RadioButton&lt;Update&gt;(Update.AtNight, "Install at night", "When nobody uses the computer"),
///     new RadioButton&lt;Update&gt;(Update.Never, "Never"));
/// </code>
/// It is one stop for Tab. The arrows go to the next button and choose it. The buttons can be in other visuals in the group, such as a <see cref="Grid"/>.
/// </remarks>
public sealed partial class RadioGroup<T> : RadioGroup
{
    /// <summary>Initializes a new instance of the <see cref="RadioGroup{T}"/> class.</summary>
    /// <param name="children">The buttons, below each other, and what else is among them.</param>
    public RadioGroup(params ReadOnlySpan<Visual> children) : base(children)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="RadioGroup{T}"/> class.</summary>
    /// <param name="value">The value, such as a <see cref="State{T}"/>. A choice writes it.</param>
    /// <param name="children">The buttons, below each other, and what else is among them.</param>
    public RadioGroup(Source<T> value, params ReadOnlySpan<Visual> children) : base(children) => this.Value(value);

    /// <summary>Gets or sets the value of the chosen button. When no button has it, none is chosen.</summary>
    [Bindable]
    public partial T Value { get; set; } = default!;

    /// <summary>Sets the value as a person does, unless only the app can.</summary>
    internal void Choose(T value)
    {
        if (((Binding)Bind.Value).CanBeWritten())
        {
            Value = value;
        }
    }

    private protected override void TakeValue(RadioGroup old)
    {
        if (old is RadioGroup<T> group)
        {
            Choose(group.Value);
        }
    }
}
