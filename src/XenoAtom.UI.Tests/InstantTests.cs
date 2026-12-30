// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>By default, what the user does is there in the next frame, and then nothing moves any more.</summary>
[TestClass]
public sealed class InstantTests
{
    [TestMethod]
    [DataRow("ListView", false)]
    [DataRow("ListView", true)]
    [DataRow("Select", false)]
    [DataRow("Select", true)]
    [DataRow("Menu", false)]
    [DataRow("Menu", true)]
    [DataRow("SideBar", false)]
    [DataRow("SideBar", true)]
    public void SweepOverTenRows_LightsOneInEachFrame(string where, bool isDraft)
    {
        using var app = Show(where, isDraft, out var getRows);
        app.FinishMotion();
        var rows = getRows();
        Assert.HasCount(10, rows);
        for (var i = 0; i < rows.Length; i++)
        {
            var place = GetPlace(rows[i]);
            app.MovePointer(new PointF64(place.Right - 30, place.Center.Y));
            Assert.AreEqual($"{i}", GetLit(app, rows), "Nothing of the rows before is seen any more.");
            AssertRests(app);
            app.Advance(TimeSpan.FromSeconds(1) / 60);
        }
    }

    [TestMethod]
    public void States_EndAtOnce()
    {
        var button = new Button("Go");
        using var app = Show(new VStack(button, new Probe(100, 50)));
        var normal = app.Capture();
        app.Find<Button>().Hover();
        var hovered = app.Capture();
        AssertDiffers(normal, hovered);
        Send(app, InputEventKind.PointerPressed);
        AssertDiffers(hovered, app.Capture());
        Send(app, InputEventKind.PointerReleased);
        AssertSame(hovered, app.Capture());
        AssertRests(app);
        app.MovePointer(new PointF64(50, 100));
        AssertSame(normal, app.Capture());
        AssertRests(app);
    }

    [TestMethod]
    public void ControlWithAState_SharesItsPicture()
    {
        using var app = Show(new VStack([.. Enumerable.Range(0, 5).Select(static i => new Button($"{i}"))]));
        var pictures = Count();
        app.FindAll<Button>()[2].Hover();
        Assert.AreEqual(pictures, Count());
        app.Run(() => app.Application.Use(app.Application.Theme with { AnimatesControls = true }));
        Assert.AreNotEqual(pictures, Count(), "One that fades is alone.");

        int Count() => app.Window.View!.Scenes.Front.Nodes.Length;
    }

    /// <summary>A part of a window decides for itself.</summary>
    [TestMethod]
    public void AnimatesControls_CountsForAPart()
    {
        var (still, moving) = (new Button("Still"), new Button("Moving"));
        using var app = Show(new VStack(still, moving, new Probe(100, 50)));
        app.Run(() => moving.Use(app.Application.Theme with { AnimatesControls = true }));
        app.FinishMotion();
        app.MovePointer(GetPlace(still).Center);
        app.MovePointer(new PointF64(50, 150));
        AssertRests(app);
        app.MovePointer(GetPlace(moving).Center);
        app.MovePointer(new PointF64(50, 150));
        Assert.IsNotNull(app.Platform.NextFrame);
        app.FinishMotion();
    }

    private static TestApplication Show(Visual content)
        => new(() => new Window("Test") { Width = 300, Height = 400, Content = content }, new TestOptions { Features = new TestOptions().Features & ~PlatformFeatures.Popups });

    private static TestApplication Show(string where, bool isDraft, out Func<Visual[]> getRows)
    {
        string[] names = [.. Enumerable.Range(0, 10).Select(static i => $"Item {i}")];
        TestApplication app;
        switch (where)
        {
            case "ListView":
                var list = new ListView<string, string>(new BindableList<string>(names), static name => name, static item => new TextBlock(() => item.Value));
                app = Show(list);
                getRows = () => [.. app.FindAll<ListRow>().Select(static row => row.Visual)];
                break;
            case "Select":
                app = Show(new VStack(new Select<string>(names[0], names) { Width = 200 }) { Padding = new InsetsF64(40) });
                app.Find<Select>().Click();
                getRows = () => [.. app.FindAll<SelectItem>().Select(static row => row.Visual)];
                break;
            case "Menu":
                var button = new Button("Menu");
                app = Show(new VStack(button));
                app.Run(() => new Menu([.. names.Select(static name => (Visual)new MenuItem(name, static () => { }))]).Open(button));
                getRows = () => [.. app.FindAll<MenuItem>().Select(static row => row.Visual)];
                break;
            default:
                app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = PageList.All[^1].Name, Skin = isDraft ? SkinChoice.Draft : SkinChoice.Timbre }));
                
                // The page that is open is the last one, so the list is at its end. The upper row can be cut off, and the last one is lit.
                getRows = () => [.. app.FindAll<NavigationRow>().Select(static row => row.Visual).OrderBy(static row => row.GetPositionInWindow().Y).TakeLast(11).Take(10)];
                break;
        }

        if (isDraft && where != "SideBar")
        {
            app.Run(() => app.Application.Use(new DraftSkin()));
        }

        return app;
    }

    /// <summary>Gets the rows that do not look like most of them, at a place where none has a text.</summary>
    private static string GetLit(TestApplication app, Visual[] rows)
    {
        var picture = app.Capture();
        var colors = rows.Select(row =>
        {
            var place = GetPlace(row);
            return BitConverter.ToUInt32(picture.GetRow((int)place.Center.Y)[(((int)place.Right - 12) * 4)..]);
        }).ToArray();
        var usual = colors.GroupBy(static color => color).MaxBy(static group => group.Count())!.Key;
        return string.Join(", ", Enumerable.Range(0, rows.Length).Where(i => colors[i] != usual));
    }

    /// <summary>Nothing asks for another frame.</summary>
    private static void AssertRests(TestApplication app)
    {
        Assert.IsNull(app.Platform.NextFrame);
        Assert.IsFalse(app.Window.View!.IsMoving);
    }

    private static RectF64 GetPlace(Visual visual) => new(visual.GetPositionInWindow(), visual.Size);

    private static void Send(TestApplication app, InputEventKind kind)
        => app.Send(new InputEvent { Kind = kind, Position = GetPlace(app.Find<Button>().Visual).Center, Button = PointerButton.Left });

    private static void AssertSame(Bitmap expected, Bitmap actual) => Assert.IsTrue(expected.Pixels.SequenceEqual(actual.Pixels));

    private static void AssertDiffers(Bitmap expected, Bitmap actual) => Assert.IsFalse(expected.Pixels.SequenceEqual(actual.Pixels));
}
