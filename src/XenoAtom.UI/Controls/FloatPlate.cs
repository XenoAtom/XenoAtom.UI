// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The plate of something that floats above the window: a popup, a menu, a hint or a dialog.</summary>
public sealed partial class FloatPlate : Control
{
    internal FloatPlate(Visual content) => SetOnlyChild(content);

    /// <summary>Gets what is on it.</summary>
    public Visual? Content
    {
        get => GetOnlyChild();
        internal set => SetOnlyChild(value);
    }

    /// <summary>Gets or sets the space between the edge and the content.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial InsetsF64 Padding { get; set; }

    /// <inheritdoc/>
    /// <remarks>A press on its edge is not one beside it.</remarks>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetFloatPlate(this);
    }
}
