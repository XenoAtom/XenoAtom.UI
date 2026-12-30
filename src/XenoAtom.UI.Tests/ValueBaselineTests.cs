// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What has no text of its own stands on the line of the text beside it.</summary>
[TestClass]
public sealed class ValueBaselineTests
{
    private static readonly Func<Visual>[] s_controls =
    [
        static () => new CheckBox { Name = "Check" },
        static () => new Switch { Name = "Switch" },
        static () => new Slider { Name = "Slider" },
    ];

    [TestMethod]
    [DataRow(false, 1d)]
    [DataRow(false, 1.5)]
    [DataRow(true, 1d)]
    public void AControlWithoutAText_IsInTheMiddleOfTheTextBesideIt(bool isDraft, double textScale)
    {
        foreach (var create in s_controls)
        {
            var (label, control) = (new TextBlock("Volume"), create());
            using var app = new TestApplication(() => new Window("Test") { Content = new Grid { ColumnSpacing = 8 }.Columns(Track.Auto, Track.Auto).Cell(0, 0, label).Cell(0, 1, control) });
            app.Run(() => app.Application.Use(isDraft ? new DraftSkin() : Skin.Default).Use(Theme.Nocturne with { TextScale = textScale }));
            app.Turn();
            var (text, mark) = (GetMiddle(label), GetMiddle(control));
            Assert.AreEqual(text, mark, 1, $"{control}");
        }

        static double GetMiddle(Visual visual) => visual.GetPositionInWindow().Y + (visual.Size.Height / 2);
    }
}
