// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A secret in a window of a <see cref="WindowArea"/> is covered in each picture, wherever the window is or goes.</summary>
[TestClass]
public sealed class WindowAreaSecretTests
{
    [TestMethod]
    [DataRow("stands")]
    [DataRow("is dragged")]
    [DataRow("glides")]
    [DataRow("has closed")]
    [DataRow("lies below another one")]
    public void APicture_DoesNotTellTheSecret(string state)
    {
        var one = Take("hunter2", state, showsSecrets: false);
        Assert.IsTrue(BitmapComparison.Compare(one, Take("secret2", state, showsSecrets: false)).IsEqual);
        if (state != "has closed")
        {
            // The two are different where nobody covers them, so the comparison means something.
            Assert.IsFalse(BitmapComparison.Compare(Take("hunter2", state, showsSecrets: true), Take("secret2", state, showsSecrets: true)).IsEqual);
        }
    }

    private static Bitmap Take(string password, string state, bool showsSecrets)
    {
        var area = new WindowArea();
        var window = new Window("Sign in") { Width = 200, Height = 120, Content = new VStack(new TextBlock("Password"), new Secret(new TextBlock(password) { Width = 80, Height = 20 })) };
        using var app = new TestApplication(() => new Window("Around") { Width = 400, Height = 300, TitleBar = null, Content = area }, new TestOptions { HasMotion = state == "glides" });
        app.Activate();
        app.Run(() => area.Show(window));
        app.Run(() => area.SetPlace(window, RectF64.FromSize(20, 20, 200, 120)));
        switch (state)
        {
            case "is dragged":
                app.MovePointer(new PointF64(80, 30));
                app.PointerDown();
                app.MovePointer(new PointF64(140, 90));
                break;
            case "glides":
                app.FinishMotion();
                app.Run(() => window.State = WindowState.Maximized);
                app.Advance(TimeSpan.FromMilliseconds(60));
                break;
            case "has closed":
                app.Run(window.Close);
                break;
            case "lies below another one":
                app.Run(() =>
                {
                    var other = new Window("Other") { Width = 120, Height = 80, Content = new TextBlock("Text") };
                    area.Show(other);
                    area.SetPlace(other, RectF64.FromSize(150, 90, 120, 80));
                });
                break;
        }

        return app.Inspector.Render(new PictureRequest { ShowSecrets = showsSecrets }).Bitmap!;
    }

    private sealed class Secret : Visual
    {
        public Secret(Visual content) => AddChild(content);

        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.IsSecret) = (Role.PasswordBox, true);
    }
}
