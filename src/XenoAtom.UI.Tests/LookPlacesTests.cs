// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Another look fades only when everything stays at its place. Otherwise each text would be seen twice.</summary>
[TestClass]
public sealed class LookPlacesTests
{
    [TestMethod]
    public void OtherColors_Fade()
    {
        using var app = Show();
        AssertFades(app, () => app.Application.Use(Theme.Aubade));
        AssertFades(app, () => app.Application.Use(Theme.Aubade.WithAccent(Color.FromSrgb(0xE0, 0x40, 0x80))));
        AssertFades(app, () => app.Window.Use(Theme.Nocturne));
    }

    [TestMethod]
    public void OtherSizes_AreThereAtOnce()
    {
        using var app = Show();
        AssertIsThere(app, () => app.Application.Use(Theme.Nocturne with { Density = Density.Touch }));
        AssertIsThere(app, () => app.Application.Use(Theme.Aubade with { TextScale = 1.5 }));
        AssertIsThere(app, () => app.Window.FlowDirection = FlowDirection.RightToLeft);
    }

    [TestMethod]
    public void OtherSizesAndThenColors_InOneUpdate_AreThereAtOnce()
    {
        using var app = Show();
        AssertIsThere(app, () =>
        {
            app.Application.Use(Theme.Nocturne with { Density = Density.Touch });
            app.Application.Use((Theme.Nocturne with { Density = Density.Touch }).WithAccent(Color.FromSrgb(0xE0, 0x40, 0x80)));
        });
    }

    [TestMethod]
    public void ANewLayout_EndsAFadeThatIsOnItsWay()
    {
        using var app = Show();
        app.Run(() => app.Application.Use(Theme.Aubade));
        Assert.IsNotNull(app.Platform.NextFrame);
        AssertIsThere(app, () => app.Application.Use(Theme.Aubade with { Density = Density.Compact }));
    }

    [TestMethod]
    public void ASkin_FadesWhenNothingGetsAnotherPlace()
    {
        using var app = Show(new Plate { Width = 100, Height = 60 });
        AssertFades(app, () => app.Application.Use(new DraftSkin()));
    }

    [TestMethod]
    public void ASkinWithOtherSizes_IsThereAtOnce()
    {
        using var app = Show();
        AssertIsThere(app, () => app.Application.Use(new WideSkin()));
    }

    private static void AssertFades(TestApplication app, Action change)
    {
        app.Run(change);
        Assert.IsNotNull(app.Platform.NextFrame);
        app.FinishMotion();
        Assert.IsNull(app.Platform.NextFrame);

        // The next change is one of its own, and not one of many as with a slider for the color.
        app.Advance(TimeSpan.FromMilliseconds(100));
    }

    private static void AssertIsThere(TestApplication app, Action change)
    {
        app.Run(change);

        // Another frame can wait for its moment already. A fade needs several.
        app.Advance(TimeSpan.FromMilliseconds(20));
        Assert.IsNull(app.Platform.NextFrame);
    }

    private static TestApplication Show(Visual? content = null)
        => new(() => new Window("Test") { Width = 300, Height = 200, Content = content ?? new VStack(new TextBlock("Text"), new Button("Button"), new CheckBox("Box") { IsOn = true }) }, Moving.Options);

    private sealed class WideSkin : Skin
    {
        public override ControlRenderer<Button> GetButton(Button button) => new WideButton();
    }

    private sealed class WideButton : TimbreButton
    {
        public override SizeHints Measure(Button control, MeasureContext context) => base.Measure(control, context).Inflate(new InsetsF64(20));
    }
}
