// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A control of a library asks the skin for its renderer in each frame that draws it.</summary>
[TestClass]
public sealed partial class SkinPartAllocationTests
{
    [TestMethod]
    [DoNotParallelize]
    public void ControlOfALibrary_IsDrawn_WithoutAllocations()
    {
        var gauge = new Gauge();
        using var app = TestApplication.Show(new VStack(gauge).Use(new Skin { Parts = [new OtherPart(), new GaugeSkin()] }));
        Assert.AreEqual(20, gauge.Size.Width);
        var bytes = app.Allocations(() =>
        {
            gauge.IsLit = !gauge.IsLit;
            app.Turn();
        });
        Assert.AreEqual(0L, bytes);
    }

    private sealed class OtherPart : SkinPart;

    private sealed class GaugeSkin(double size = 20) : SkinPart
    {
        public static GaugeSkin Default { get; } = new(10);

        public GaugeRenderer Renderer { get; } = new(size);
    }

    private sealed partial class Gauge : Control
    {
        [Bindable]
        public partial bool IsLit { get; set; }

        protected override ControlRenderer GetRenderer(Skin skin) => skin.Part(GaugeSkin.Default).Renderer;
    }

    private sealed class GaugeRenderer(double size) : ControlRenderer<Gauge>
    {
        public override SizeHints Measure(Gauge control, MeasureContext context) => new(new SizeF64(size, size));

        public override void Render(Gauge control, DrawContext context) => context.Fill(context.Bounds, control.IsLit ? ThemeColor.Accent : ThemeColor.Well);
    }
}
