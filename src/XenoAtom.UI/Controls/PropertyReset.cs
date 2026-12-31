// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The dot of a <see cref="PropertyRow"/>, which is there while the value is not the default. A press brings the default back.</summary>
public sealed class PropertyReset : Pressable
{
    private readonly PropertyRow _row;

    internal PropertyReset(PropertyRow row)
    {
        _row = row;
        this.IsVisible(() => row.CanReset);
        this.Tooltip(() => UIStrings.Of(this).GetResetName(row.Property.Name));
    }

    /// <inheritdoc/>
    internal override bool IsFocusedByPress => false;

    /// <inheritdoc/>
    protected override bool TakesEnter => true;

    /// <inheritdoc/>
    protected override void OnPress()
    {
        // The dot goes, and the keyboard would go with it.
        if (IsFocused)
        {
            _row.Control?.Focus();
        }

        if (_row.Control is RemoteBox box)
        {
            // It says what is wrong, when the other side refuses.
            box.Reset();
        }
        else
        {
            _row.Property.Reset();
        }
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.Button;
        semantics.Name = UIStrings.Of(this).GetResetName(_row.Property.Name);
    }

    /// <inheritdoc/>
    /// <remarks>It stands in a row, where a pointer that moves would leave a trail.</remarks>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetPropertyReset(this);
    }
}
