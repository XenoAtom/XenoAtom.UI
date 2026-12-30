// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;

namespace XenoAtom.UI.Controls;

/// <summary>Says in the place of a component that it has failed.</summary>
internal sealed class FailedPart : Structure
{
    public FailedPart(Component component, Exception exception) => SetContent(new Plate(new VStack(
        new TextBlock { Kind = TextKind.Subheading }.Text(() => UIStrings.Of(component).PartHasFailed),
        new TextBlock(exception.Message) { Color = ThemeColor.InkSoft },
        new Button(new TextBlock().Text(() => UIStrings.Of(component).TryAgain)).Click(component.BuildAgain)).Spacing(8))
    {
        // As large as it needs to be: a plate fills its place otherwise.
        HorizontalAlignment = HorizontalAlignment.Auto,
        VerticalAlignment = VerticalAlignment.Auto,
        ClipToBounds = true,
    });

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Group;

    internal override void UpdateContent()
    {
    }
}
