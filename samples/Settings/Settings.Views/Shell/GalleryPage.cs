// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;
using Settings.Views;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Settings.Shell;

/// <summary>The page for the look of the gallery. It is written by hand, because it shows the look before the gallery has it.</summary>
/// <param name="group">The group <c>gallery</c>.</param>
public sealed class GalleryPage(GroupEditor group) : SettingsPage(group)
{
    private static readonly DraftSkin s_draft = new();

    /// <inheritdoc/>
    protected override Visual BuildContent() => new VStack(
        new ComputedVisual(CreatePreview),
        new Form(Edit("theme"), Edit("accent"), Edit("skin"), Edit("density"), Edit("textSize"), Edit("tempo"), Edit("motion"), Edit("isRightToLeft"))) { Spacing = 20, HorizontalAlignment = HorizontalAlignment.Stretch };

    private static Color? GetAccent(string? name) => name switch
    {
        "Teal" => Color.FromOklch(.74, .12, 190),
        "Green" => Color.FromOklch(.74, .15, 152),
        "Amber" => Color.FromOklch(.78, .14, 80),
        "Rose" => Color.FromOklch(.70, .17, 5),
        "Violet" => Color.FromOklch(.68, .16, 300),
        _ => null,
    };

    /// <summary>A small part of an app in the look that is chosen. It is no control: nobody can use it, and a screen reader has the fields below.</summary>
    private Plate CreatePreview()
    {
        var name = GetText("theme");
        var look = new SettingsLook
        {
            Density = Enum.TryParse<Density>(GetText("density"), out var density) ? density : Density.Regular,
            TextScale = (double)(SettingJson.ReadNumber(((ValueSetting)Group.Find("textSize")!).Normalized) ?? 100) / 100,
            Accent = GetAccent(GetText("accent")),
        };
        var theme = look.Adjust(name == "System" ? Application.Current.Theme : SettingsLook.GetTheme(name));
        return new Plate(new WrapStack(
            new Button(new TextBlock(() => Words.Save)) { Kind = ButtonKind.Primary },
            new Button(new TextBlock(() => Words.Cancel)),
            new Switch { VerticalAlignment = VerticalAlignment.Center }.IsOn(true).Name("Switch"),
            new Slider(.6) { Width = 110, Name = "Slider", VerticalAlignment = VerticalAlignment.Center }) { Spacing = 8 })
        {
            IsQuiet = true,
            IsHitTestVisible = false,
            VerticalAlignment = VerticalAlignment.Top,
        }.IsEnabled(true).FlowDirection(SettingJson.ReadBoolean(((ValueSetting)Group.Find("isRightToLeft")!).Value) == true ? FlowDirection.RightToLeft : FlowDirection.LeftToRight)
            .Use(theme).Use(GetText("skin") == "Draft" ? s_draft : Skin.Default);
    }

    private string? GetText(string path) => SettingJson.ReadText(((ValueSetting)Group.Find(path)!).Value);
}
