using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace Starter._1.Controls;

/// <summary>An icon on a small plate in its color. It has one look, so it draws itself and needs no renderer.</summary>
public sealed partial class Chip : Visual
{
    [Bindable]
    public partial IconData? Icon { get; set; }

    [Bindable]
    public partial ThemeColor Hue { get; set; } = ThemeColor.Accent;

    /// <summary>Gets or sets its width and height with texts of 100 %.</summary>
    [Bindable]
    public partial double Side { get; set; } = 40;

    /// <summary>Gets the color of a sign on a hue. The hues of a dark theme are light, and those of a light one dark.</summary>
    internal static ThemeColor GetInk(Theme theme) => theme.Mode == ThemeMode.Light ? Colors.White : Colors.Black;

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var side = context.Round(Side * context.Sizes.TextScale);
        return new SizeHints(new SizeF64(side, side));
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        var bounds = context.Bounds;
        context.Fill(bounds, bounds.Height * .28, Hue);
        if (Icon is { } icon)
        {
            context.Icon(icon, bounds.Deflate(new InsetsF64(bounds.Height * .22)), GetInk(context.Theme));
        }
    }

    /// <inheritdoc/>
    protected override void Describe(ref Semantics semantics)
    {
        // With a name it stands for a word, such as in a button. Without one it only decorates.
        if (Name is not null)
        {
            semantics.Role = Role.Image;
        }
    }
}
