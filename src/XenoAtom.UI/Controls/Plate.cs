// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Controls;

/// <summary>A pane of a window. Text and controls stand on it. It fills the room that it gets.</summary>
public sealed partial class Plate : Control
{
    /// <summary>Initializes a new instance of the <see cref="Plate"/> class.</summary>
    public Plate()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        Padding = new InsetsF64(16);
    }

    /// <summary>Initializes a new instance of the <see cref="Plate"/> class.</summary>
    /// <param name="content">What is on it.</param>
    public Plate(Visual content) : this() => Content = content;

    /// <summary>Gets or sets what is on the plate.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Content
    {
        get => GetOnlyChild();
        set => SetOnlyChild(value);
    }

    /// <summary>Gets or sets the space between the edge and the content. By default 16.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial InsetsF64 Padding { get; set; }

    /// <summary>Gets or sets whether the plate stays in the background, such as one with a navigation or a status bar.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool IsQuiet { get; set; }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetPlate(this);
    }
}
