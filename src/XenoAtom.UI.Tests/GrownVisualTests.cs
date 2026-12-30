// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What was cut off while it grew.</summary>
[TestClass]
public sealed class GrownVisualTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AButtonThatHasGrown_HasItsWholeShadow(bool isFinished)
    {
        var text = new State<string>("Save everything");
        var expected = Capture(text, static _ => { });
        text.Value = "Save";
        var actual = Capture(text, app =>
        {
            app.Run(() => text.Value = "Save everything");
            if (isFinished)
            {
                app.FinishMotion();
            }
            else
            {
                app.Advance(TimeSpan.FromSeconds(1));
            }
        });
        var comparison = BitmapComparison.Compare(expected, actual);
        Assert.IsTrue(comparison.IsEqual, $"{comparison}");
    }

    private static Bitmap Capture(State<string> text, Action<TestApplication> play)
    {
        using var app = new TestApplication(
            () => new Window("Test") { Width = 240, Height = 80, Content = new VStack(new Button(new TextBlock(() => text.Value)).Animate(Motion.Eighth)) { Padding = new InsetsF64(20) } },
            new TestOptions { SystemSettings = new() { IsDark = false } });
        play(app);
        return app.Capture();
    }
}
