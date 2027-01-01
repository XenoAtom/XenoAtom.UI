// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;

namespace XenoAtom.UI.Controls;

/// <summary>Says in the place of a scene why there is none.</summary>
internal sealed class SceneNotice : Structure
{
    public SceneNotice(SceneView view, Exception? error)
    {
        var lines = new VStack(
            new TextBlock { Kind = TextKind.Subheading, TextAlign = TextAlign.Center, HorizontalAlignment = HorizontalAlignment.Center }.Text(() => error is null ? UIStrings.Of(view).SceneIsNotSupported : UIStrings.Of(view).SceneHasFailed),
            new TextBlock { Color = ThemeColor.InkSoft, TextAlign = TextAlign.Center, HorizontalAlignment = HorizontalAlignment.Center }.Text(() => error?.Message ?? UIStrings.Of(view).SceneNeedsGraphics))
        {
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        if (error is not null)
        {
            lines.Add(new Button(new TextBlock().Text(() => UIStrings.Of(view).TryAgain)) { HorizontalAlignment = HorizontalAlignment.Center }.Click(view.Retry));
        }

        SetContent(lines);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Group;

    internal override void UpdateContent()
    {
    }
}
