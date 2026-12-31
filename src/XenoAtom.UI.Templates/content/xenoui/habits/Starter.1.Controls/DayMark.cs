using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Starter._1.Controls;

/// <summary>A day that somebody marks as done. The control knows what it does, and <see cref="DayMarkRenderer"/> how it looks.</summary>
/// <remarks>The pointer, the keys and what a screen reader needs come from <see cref="Toggleable"/>.</remarks>
public sealed partial class DayMark : Toggleable
{
    /// <summary>Gets or sets its color when it is done.</summary>
    [Bindable]
    public partial ThemeColor Hue { get; set; } = ThemeColor.Accent;

    /// <summary>Gets or sets whether it is the day that counts most, such as today.</summary>
    [Bindable]
    public partial bool IsMain { get; set; }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin) => DayMarkRenderer.Default;

    /// <inheritdoc/>
    protected override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.CheckBox;
    }
}
