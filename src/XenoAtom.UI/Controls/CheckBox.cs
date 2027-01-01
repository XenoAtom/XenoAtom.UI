// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Something that is on or off in a form, and counts when the form is applied. What counts at once is a <see cref="Switch"/>.</summary>
/// <remarks>
/// <code>
/// new CheckBox("Restart when it fails").IsOn(service.Bind.Restarts)
/// </code>
/// </remarks>
public sealed partial class CheckBox : Toggleable, ICanBeEmpty
{
    /// <summary>Initializes a new instance of the <see cref="CheckBox"/> class. Without a label it needs a <see cref="Visual.Name"/>.</summary>
    public CheckBox()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="CheckBox"/> class.</summary>
    /// <param name="content">The label. It can be pressed too.</param>
    public CheckBox(Visual content) => Content = content;

    /// <summary>Initializes a new instance of the <see cref="CheckBox"/> class.</summary>
    /// <param name="text">The label.</param>
    /// <param name="description">A quiet line below the label that says more.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public CheckBox(string text, string description) => Content = new DescribedText(text, description);

    /// <summary>
    /// Gets or sets whether only some of the things for which it stands are on. It shows a line then, whatever <see cref="Toggleable.IsOn"/> is. A press turns all of them on.
    /// </summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool IsMixed { get; set; }

    /// <summary>Gets or sets whether it is a part of a row. Then the list has the keyboard, and Space in it does what a press here does.</summary>
    internal bool IsInRow { get; set; }

    /// <inheritdoc/>
    internal override bool IsFocusedByPress => !IsInRow;

    /// <inheritdoc/>
    internal override bool IsFocusStop => !IsInRow;

    /// <summary>What is off is not accepted, and neither is a part of it.</summary>
    bool ICanBeEmpty.HasNoValue => !IsOn || IsMixed;

    /// <inheritdoc/>
    /// <remarks><see cref="IsMixed"/> has the bit 8.</remarks>
    protected override int FadingStates => base.FadingStates | (IsMixed ? 8 : 0);

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetCheckBox(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.CheckBox;
        semantics.Toggle = IsMixed ? SemanticToggle.Mixed : semantics.Toggle;
    }

    private protected override void TakeState(Toggleable old)
    {
        base.TakeState(old);
        Mix(((CheckBox)old).IsMixed);
    }

    private protected override void TurnAround()
    {
        var isOn = IsMixed || !IsOn;
        Mix(false);
        Turn(isOn);
        Field.FindRequired(this)?.OnEdited(isDeleted: !isOn);
    }

    private void Mix(bool isMixed)
    {
        if (Bind.IsMixed.CanWrite)
        {
            IsMixed = isMixed;
        }
    }
}
