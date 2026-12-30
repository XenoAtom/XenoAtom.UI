// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A <see cref="SegmentedControl"/> that has less room than its segments need in one row.</summary>
[TestClass]
public sealed class SegmentedRowsTests
{
    [TestMethod]
    public void InTwoRows_ItKeepsTheContract() => ControlContract.Verify(
        static probe => new SegmentedControl<string>("Compact", "Compact", "Regular", "Touch") { MaxWidth = 150 }.OnChosen(probe.Acted).Name("Density"),
        new ContractOptions { Change = static control => ((SegmentedControl<string>)control).Value = ((SegmentedControl<string>)control).Value == "Touch" ? "Compact" : "Touch" });

    /// <summary>In less room than all segments need in one row, each one is still there as a whole.</summary>
    [TestMethod]
    public void InLessRoom_TheSegmentsGoIntoRows() => StateSheet.Capture(
        static () => new SegmentedControl<string>("Compact", "Compact", "Regular", "Touch", "As the system") { MaxWidth = 200 },
        new StateSheetOptions
        {
            Scale = 1,
            Densities = [Density.Regular, Density.Touch],
            Themes = [Theme.Nocturne, Theme.Aubade with { TextScale = 2 }],
            Skins = [Skin.Default, new DraftSkin()],
            States =
            [
                ControlState.Normal,
                new("In the last row", static (app, control) => control.Find(Role.RadioButton, "As the system").Select()),
                new("Hovered", static (app, control) => control.Find(Role.RadioButton, "Touch").Hover()),
                ControlState.Focused,
                ControlState.Disabled,
                new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
            ],
        }).Verify();

    [TestMethod]
    [DataRow(1)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    public void EachSegment_IsInTheControl_InEachWidth(double scale)
    {
        var control = new SegmentedControl<string>("Compact", "Compact", "Regular", "Touch", "As the system");
        using var app = TestApplication.Show(new VStack(control) { HorizontalAlignment = HorizontalAlignment.Stretch });
        app.SetScale(scale);
        var rows = new HashSet<int>();
        for (var width = 400; width >= 90; width -= 7)
        {
            app.Resize(new SizeF64(width, 400));
            Assert.IsLessThanOrEqualTo(width + (1 / scale), control.Size.Width);
            var tops = new SortedSet<double>();
            var (right, bottom, rowBottom) = (0d, 0d, 0d);
            foreach (var segment in control.Segments)
            {
                var place = new RectF64(segment.Position, segment.Size);
                Assert.IsTrue(place.Left >= 0 && place.Right <= control.Size.Width && place.Bottom <= control.Size.Height, $"{width}: {segment.Name} is at {place} in {control.Size}.");
                if (tops.Add(place.Top))
                {
                    (right, bottom) = (0, rowBottom);
                }

                Assert.IsTrue(place.Top >= bottom && place.Left >= right, $"{width}: {segment.Name} lies over another one.");
                (right, rowBottom) = (place.Right, Math.Max(rowBottom, place.Bottom));
            }

            rows.Add(tops.Count);
        }

        CollectionAssert.IsSubsetOf(new[] { 1, 2, 3 }, rows.ToArray());
    }

    [TestMethod]
    public void Arrows_GoThroughAllRows()
    {
        var value = new State<string>("Compact");
        var control = new SegmentedControl<string>(value, "Compact", "Regular", "Touch") { MaxWidth = 150 };
        using var app = TestApplication.Show(control);
        Assert.AreNotEqual(control.Segments[0].Position.Y, control.Segments[2].Position.Y);
        control.Focus();
        app.PressKey(Key.Right);
        app.PressKey(Key.Right);
        Assert.AreEqual("Touch", value.Value);
        app.PressKey(Key.Left);
        Assert.AreEqual("Regular", value.Value);
        app.Find(Role.RadioButton, "Touch").Click();
        Assert.AreEqual("Touch", value.Value);
    }

    /// <summary>A bar gives a control that can shrink less room than it wants, and the segments take a second row for it.</summary>
    [TestMethod]
    public void InARow_ItGivesUpWidth()
    {
        var control = new SegmentedControl<string>("Compact", "Compact", "Regular", "Touch");
        using var app = TestApplication.Show(new HStack(new Button("Before"), control) { Spacing = 8 });
        app.Resize(new SizeF64(240, 200));
        Assert.IsTrue(control.Position.X + control.Size.Width <= 240);
        Assert.IsGreaterThan(control.Segments[0].Position.Y, control.Segments[2].Position.Y);
    }

    /// <summary>A control that is higher than its scroll viewer shows the row that a key has chosen.</summary>
    [TestMethod]
    public void AKey_ScrollsToTheChosenRow()
    {
        var control = new SegmentedControl<string>("Compact", "Compact", "Regular", "Touch", "As the system") { MaxWidth = 90 };
        using var app = TestApplication.Show(new ScrollViewer(control) { Width = 120, Height = 50 });
        control.Focus();
        app.PressKey(Key.End);
        app.FinishMotion();
        Assert.AreEqual(control.Segments[3].Size.Height, SnapshotBuilder.GetVisibleBounds(control.Segments[3]).Height, 1);
        app.PressKey(Key.Home);
        app.FinishMotion();
        Assert.AreEqual(control.Segments[0].Size.Height, SnapshotBuilder.GetVisibleBounds(control.Segments[0]).Height, 1);
    }

    /// <summary>The key glides to another choice. When only the rows change, it is at its new place at once: the old one can be outside the control.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheMark_GlidesOnlyToAnotherChoice(bool isDraft)
    {
        var control = new SegmentedControl<string>("Touch", "Compact", "Regular", "Touch") { Width = 90 };
        using var app = TestApplication.Show(new VStack(control).Use(isDraft ? new DraftSkin() : Skin.Default));
        app.Run(() => app.Window.WithAnimatedControls());
        app.FinishMotion();
        app.Run(() => control.Width = 300);
        app.Turn();
        var first = app.Capture();
        app.FinishMotion();
        Assert.IsTrue(BitmapComparison.Compare(first, app.Capture()).IsEqual, "It is there at once.");

        app.Run(() => control.Value = "Compact");
        app.Advance(TimeSpan.FromMilliseconds(30));
        first = app.Capture();
        app.FinishMotion();
        Assert.IsFalse(BitmapComparison.Compare(first, app.Capture()).IsEqual, "It is on its way.");
    }
}
