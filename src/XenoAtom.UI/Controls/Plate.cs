// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A pane of a window. Text and controls stand on it. It fills the room that it gets.</summary>
/// <example>
/// <code>
/// new Plate(new VStack(title, text).Spacing(8))
/// </code>
/// </example>
public sealed partial class Plate : Control
{
    /// <summary>Initializes a new instance of the <see cref="Plate"/> class.</summary>
    public Plate()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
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

    /// <summary>Gets or sets the space between the edge and the content. By default 12.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial InsetsF64 Padding { get; set; } = new InsetsF64(12);

    /// <summary>Gets or sets whether the plate stays in the background, such as one with a navigation or a status bar.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool IsQuiet { get; set; }

    /// <summary>
    /// Gets whether the keyboard is on this plate, which is a pane of the window: <c>new Plate(files).FocusScope(FocusScope.Pane)</c>. The seam around it is lit then, so that one
    /// look says where a key goes. A window with one plate needs no such light.
    /// </summary>
    public bool IsLit
    {
        get
        {
            if (!IsPane(this) || SystemWindow is not { IsActive: true, FocusedVisual: { } focused })
            {
                return false;
            }

            // The nearest pane counts, also from a popup that belongs to something on the plate.
            var pane = focused;
            while (pane is not null && !IsPane(pane))
            {
                pane = pane.Parent;
            }

            return ReferenceEquals(pane, this);

            static bool IsPane(Visual visual) => visual.Input is { } input && (input.FocusScope & FocusScope.Pane) != 0;
        }
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetPlate(this);
    }
}
