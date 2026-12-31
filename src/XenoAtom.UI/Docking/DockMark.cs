// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Docking;

/// <summary>The light where a pane lands. It is one surface that moves from place to place.</summary>
internal sealed class DockMark : Visual
{
    /// <param name="ground">Where it is.</param>
    /// <param name="getStrength">Gets how much of the color is seen in a theme.</param>
    public DockMark(DockGround ground, Func<ThemeMode, double> getStrength)
    {
        IsHitTestVisible = false;
        var effects = GetEffects();
        effects.Bind.Animation.BindTo(new Computed<Motion>(() => ground.ControlMotions.Room));
        effects.Bind.Frame.BindTo(new Computed<VisualFrame?>(() => Scope is not { } scope ? null : new VisualFrame
        {
            Surface = new SceneFrame
            {
                Theme = scope.Theme, Radius = scope.Sizes.PlateRadius, Relief = Relief.None, Color = ThemeColor.Accent, Strength = getStrength(scope.Theme.Mode), Line = ThemeColor.Accent, LineWidth = 1.5,
            },
        }));
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, Colors.Transparent);
}
