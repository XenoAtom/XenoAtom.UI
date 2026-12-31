// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What happens to the windows in an area when the code around it changes, and what a screen reader or an agent does with them.</summary>
[TestClass]
public sealed class WindowAreaReloadTests
{
    private WindowArea _area = null!;
    private int _closed;

    [TestMethod]
    public void AWindowOfTheUser_StaysAsItIs()
    {
        using var app = Start(static _ => { });
        var field = new TextBox { Name = "Note" };
        var window = new Window("Mine") { Content = field };
        var tool = new Window("Tool") { Owner = window, IsTool = true };
        window.Closed += (_, _) => _closed++;
        app.Run(() =>
        {
            _area.Show(window);
            _area.SetPlace(window, RectF64.FromSize(30, 40, 200, 100));
            _area.Show(tool);
            field.Focus();
        });
        app.Type("one");
        var before = _area;
        Reload(app);
        Assert.AreNotSame(before, _area);
        CollectionAssert.AreEqual(new[] { window, tool }, _area.Windows.ToArray());
        Assert.AreEqual(RectF64.FromSize(30, 40, 200, 100), _area.GetPlace(window));
        app.Type("two");
        Assert.AreEqual("onetwo", field.Text);
        Assert.AreSame(window, tool.Owner);
        Assert.IsTrue(window.IsActive);
        Assert.AreEqual(0, _closed);
    }

    [TestMethod]
    public void AWindowThatTheAppOpensAgain_TakesThePlaceOfTheOneBefore()
    {
        using var app = Start(area =>
        {
            foreach (var title in (ReadOnlySpan<string>)["A", "B"])
            {
                var window = new Window(title) { Width = 200, Height = 100, Content = new TextBox { Name = title } };
                window.Closed += (_, _) => _closed++;
                area.Show(window);
            }
        });
        var a = _area.Windows.Single(static window => window.Title == "A");
        var tool = new Window("Tool") { Owner = a };
        app.Run(() =>
        {
            _area.SetPlace(a, RectF64.FromSize(50, 60, 220, 110));
            _area.Show(tool);
            a.Activate();
        });
        app.Find(Role.TextBox, "A").Focus();
        app.Type("one");
        Reload(app);
        Assert.AreEqual("B A Tool", string.Join(" ", _area.Windows.Select(static window => window.Title)));
        var next = _area.Windows[1];
        Assert.AreNotSame(a, next);
        Assert.AreEqual(RectF64.FromSize(50, 60, 220, 110), _area.GetPlace(next));
        Assert.AreSame(next, tool.Owner);
        Assert.IsTrue(next.IsActive);
        Assert.AreEqual(2, _closed, "The two before are gone.");
        Assert.HasCount(4, app.Application.Windows);
        app.Type("two");
        Assert.AreEqual("onetwo", app.Find(Role.TextBox, "A").Node.Value);
    }

    [TestMethod]
    public void WindowsThatBelongToEachOther_AreThereOnce()
    {
        // The new code opens A and C again. C belongs to a window of the user, which belongs to A.
        Window? mine = null;
        using var app = Start(area =>
        {
            area.Show(new Window("A"));
            area.Show(new Window("C"));
        });
        app.Run(() =>
        {
            mine = new Window("Mine") { Owner = _area.Windows.Single(static window => window.Title == "A") };
            _area.Show(mine);
            _area.Windows.Single(static window => window.Title == "C").Close();
            _area.Show(new Window("C") { Owner = mine });
            var tool = new Window("Tool") { Owner = mine };
            _area.Show(tool);
            tool.State = WindowState.Hidden;
        });
        for (var i = 0; i < 2; i++)
        {
            Reload(app);
            Assert.AreEqual("A C Mine Tool", string.Join(" ", _area.Windows.Select(static window => window.Title).Order(StringComparer.Ordinal)));
            Assert.AreSame(_area.Windows.Single(static window => window.Title == "A"), mine!.Owner);
            Assert.IsTrue(_area.Windows.Single(static window => window.Title == "Tool").State.HasFlag(WindowState.Hidden));
        }
    }

    [TestMethod]
    public void AScreenReader_BringsAWindowToTheFront_AndClosesIt()
    {
        using var app = Start(static area =>
        {
            area.Show(new Window("A"));
            area.Show(new Window("B"));
        });
        app.Activate();
        app.Find(Role.Window, "A").Focus();
        Assert.AreEqual("A", _area.Windows[1].Title);
        Assert.IsTrue(_area.Windows[1].IsActive);
        app.Find(Role.Window, "A").Dismiss();
        Assert.AreEqual("B", _area.Windows.Single().Title);
    }

    [TestMethod]
    public void AnAreaThatGoes_GivesTheKeyboardToItsNeighbor()
    {
        using var app = Start(static area => area.Show(new Window("A") { Content = new TextBlock("Text") }));
        app.Activate();
        app.Run(_area.Windows[0].Activate);
        Assert.IsTrue(_area.Windows[0].IsActive);
        app.Run(() => ((VStack)_area.Parent!).Remove(_area));
        Assert.AreEqual("Outside", ((Button?)app.Window.FocusedVisual)?.Name);
    }

    private TestApplication Start(Action<WindowArea> open)
    {
        var app = new TestApplication(() =>
        {
            _area = new WindowArea { Width = 500, Height = 300 };
            open(_area);
            return new Window("Around") { Width = 600, Height = 440, Content = new VStack(_area, new Button("Outside") { Name = "Outside" }) };
        });
        app.Activate();
        return app;
    }

    private static void Reload(TestApplication app) => app.Run(() => Assert.IsTrue(HotReload.Reload(app.Application)));
}
