// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws one part of a <see cref="SplitButton"/> as a frame.</summary>
public class DraftSplitButtonPart : TimbreSplitButtonPart
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftSplitButtonPart Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(SplitButtonPart control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, isEnabled, kind) = (context.Bounds, control.IsEffectivelyEnabled, control.Owner.Kind);
        if (isEnabled && (control.IsDown || control.IsHovered))
        {
            context.Fill(bounds, control.IsDown ? ThemeColor.KeyDown : ThemeColor.Choice);
        }

        if (kind != ButtonKind.Quiet)
        {
            var isPrimary = kind == ButtonKind.Primary;
            context.Outline(bounds, 0, isPrimary ? 2 : 1, !isEnabled ? ThemeColor.Line : isPrimary ? ThemeColor.Accent : ThemeColor.LineStrong);
        }
    }

    /// <inheritdoc/>
    protected override void DrawFocus(SplitButtonPart control, DrawContext context)
    {
        context.Outline(context.Bounds.Inflate(3), 0, 1, ThemeColor.Accent);
    }

    /// <inheritdoc/>
    protected override ThemeColor GetInk(SplitButtonPart control)
    {
        ArgumentNullException.ThrowIfNull(control);

        // On its ground, no colored text can be read with each accent.
        return control is { IsEffectivelyEnabled: true, Owner.Kind: ButtonKind.Primary } ? control.IsDown || control.IsHovered ? ThemeColor.Ink : ThemeColor.AccentInk : base.GetInk(control);
    }
}
