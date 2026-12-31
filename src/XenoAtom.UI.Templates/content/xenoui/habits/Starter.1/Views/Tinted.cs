using XenoAtom.UI;
using XenoAtom.UI.Rendering;

namespace Starter._1.Views;

/// <summary>A ground in the soft color of the accent, for what comes first in the window.</summary>
public sealed class Tinted : Visual
{
    protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, context.Theme.Sizes.PlateRadius, ThemeColor.AccentSoft);
}
