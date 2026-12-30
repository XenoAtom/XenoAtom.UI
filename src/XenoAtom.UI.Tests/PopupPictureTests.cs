// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Pictures for tools of what is in a layer, with and without a window of its own.</summary>
[TestClass]
public sealed class PopupPictureTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ASecretLayer_IsCoveredWhereItIs(bool hasAnchor)
    {
        // What belongs to a secret is one, such as a list of suggestions.
        var secret = new Secret(new Probe(30, 60));
        using var app = Create(secret, PlatformFeatures.None);
        var before = app.Inspector.Render(default).Bitmap!;
        var layer = new Layer { Content = new Probe(40, 30) { Fill = ThemeColor.Signal }, Anchor = hasAnchor ? secret : null };
        layer.Open(secret);
        app.Turn();
        var bounds = new RectF64(layer.Content.GetPositionInWindow(), layer.Content.Size);
        Assert.IsGreaterThan(10, bounds.Top);
        var covered = app.Inspector.Render(default).Bitmap!;
        for (var y = 0; y < covered.Height; y++)
        {
            for (var x = 0; x < covered.Width; x++)
            {
                Assert.AreEqual(bounds.Contains(new PointF64(x + .5, y + .5)), GetPixel(before, x, y) != GetPixel(covered, x, y), $"{x}, {y}");
            }
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AHiddenPopup_IsInNoPicture(bool hasSecret)
    {
        using var app = Create(new Probe(30, 20), PlatformFeatures.Popups);
        if (hasSecret)
        {
            ((VStack)app.Window.Content!).Add(new Secret(new Probe(5, 5)));
            app.Turn();
        }

        var before = app.Inspector.Render(default).Bitmap!;
        var layer = Open(app, new Probe(80, 300) { Fill = ThemeColor.Ink });
        Assert.IsFalse(BitmapComparison.Compare(before, app.Inspector.Render(default).Bitmap!).IsEqual);
        layer.IsVisible = false;
        app.Turn();
        Assert.IsTrue(BitmapComparison.Compare(before, app.Inspector.Render(default).Bitmap!).IsEqual);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatFadesWhereNobodySeesIt_IsGone(bool isInPopup)
    {
        using var app = Create(new Probe(30, 20), PlatformFeatures.Popups);
        var isThere = new State<bool>(true);
        var fading = new If(isThere, static () => new Probe(20, 20) { Fill = ThemeColor.Ink }).Transition(Transition.Fade, Motion.Quarter);
        var panel = new VStack(new Probe(80, 300), fading) { Spacing = 0 }.Animate(Motion.Quarter);
        Visual around = panel;
        if (isInPopup)
        {
            around = Open(app, panel);
        }
        else
        {
            ((VStack)app.Window.Content!).Add(panel);
        }

        app.Turn();
        app.Advance(TimeSpan.FromSeconds(1));
        _ = app.Inspector.Render(default);
        isThere.Value = false;
        app.Turn();
        app.Advance(TimeSpan.FromMilliseconds(40));
        around.IsVisible = false;
        app.Turn();
        Assert.AreEqual(PictureStatus.Ready, app.Inspector.Render(default).Status);
        around.IsVisible = true;
        app.Turn();
        var back = app.Inspector.Render(default).Bitmap!;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsTrue(BitmapComparison.Compare(back, app.Inspector.Render(default).Bitmap!).IsEqual);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatIsBesideTheOwner_IsInThePicture(bool isAnimated)
    {
        using var app = Create(new Probe(30, 20), PlatformFeatures.Popups);
        var below = new Probe(40, 40) { Fill = ThemeColor.Ink };
        _ = isAnimated ? below.Animate(Motion.Quarter) : below;
        Open(app, new VStack(new Probe(80, 130), below, new Probe(80, 130)) { Spacing = 0 });
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsGreaterThan(app.Window.Size.Height, below.GetPositionInWindow().Y);
        var picture = app.Inspector.Render(new PictureRequest { Target = below.GetNodeRef(), Padding = 0 }).Bitmap!;
        Assert.AreEqual((40, 40), (picture.Width, picture.Height));
        Assert.AreEqual(GetPixel(picture, 1, 1), GetPixel(picture, 38, 38));
        below.Fill = ThemeColor.Signal;
        app.Turn();
        Assert.AreNotEqual(GetPixel(picture, 1, 1), GetPixel(app.Inspector.Render(new PictureRequest { Target = below.GetNodeRef(), Padding = 0 }).Bitmap!, 1, 1));
    }

    private static TestApplication Create(Visual content, PlatformFeatures features)
        => new(() => new Window("Test") { Width = 200, Height = 100, Content = new VStack(content) { Spacing = 0 } }, new TestOptions { Features = features, Scale = 1 });

    private static Layer Open(TestApplication app, Visual content)
    {
        var layer = new Layer { Content = content, Anchor = app.Window.Content!.Children[0] };
        layer.Open(app.Window.Content);
        app.Turn();
        Assert.IsTrue(layer.HasWindow);
        return layer;
    }

    private static uint GetPixel(Bitmap bitmap, int x, int y) => BitConverter.ToUInt32(bitmap.Pixels[((y * bitmap.Stride) + (x * 4))..]);

    private sealed class Secret : Visual
    {
        public Secret(Visual content) => AddChild(content);

        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.IsSecret) = (Role.TextBox, true);
    }
}
