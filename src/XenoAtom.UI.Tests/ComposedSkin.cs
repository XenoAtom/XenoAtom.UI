// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Tests;

/// <summary>A skin whose buttons are made of visuals.</summary>
internal sealed class ComposedSkin : Skin
{
    public override ControlRenderer<Button> GetButton(Button button) => ComposedButton.Default;
}

/// <summary>A button in a button: a frame, a text of its own, and the content of the button.</summary>
internal sealed class ComposedButton : ComposedRenderer<Button>
{
    public static readonly ComposedButton Default = new();

    public int Built { get; private set; }

    protected override Visual Build(Button button)
    {
        Built++;
        return new Plate(new HStack(
            new TextBlock { Name = "Mark" }.Text(() => button.IsHovered ? "over" : "out"),
            Part(button, () => button.Content),
            new Button("x"))
        {
            Spacing = 4,
        });
    }
}
