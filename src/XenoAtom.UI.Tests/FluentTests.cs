// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class FluentTests
{
    [TestMethod]
    public void Properties_FollowStatesInARunningApplication()
    {
        var (width, isOn) = (new State<double>(100), new State<bool>(true));
        using var app = new TestApplication(() => new Window("Test")
        {
            Content = new Button("Go").Width(width).Height(() => width.Value / 2).IsEnabled(isOn),
        });
        var button = app.Find(Role.Button);
        Assert.AreEqual(new SizeF64(100, 50), button.Bounds.Size);
        Assert.IsFalse(button.States.HasFlag(SemanticStates.Disabled));

        width.Value = 200;
        isOn.Value = false;
        app.Turn();
        Assert.AreEqual(new SizeF64(200, 100), button.Bounds.Size);
        Assert.IsTrue(button.States.HasFlag(SemanticStates.Disabled));
    }

    [TestMethod]
    public void Stretch_FillsTheRoom()
    {
        var area = new TextArea { Name = "Letter" };
        using var app = new TestApplication(() => new Window("Test") { Width = 900, Height = 700, Content = area });
        Assert.IsLessThan(900, area.Size.Width);
        Assert.IsLessThan(700, area.Size.Height);
        app.Run(() => Assert.AreSame(area, area.Stretch()));
        Assert.AreEqual(new SizeF64(900, 700), area.Size);
    }

    [TestMethod]
    public void AValueThatCanBeUnknown_FollowsOneThatIsKnown()
    {
        var done = new State<double>(.25);
        var sure = new State<double?>(null);
        var half = new Computed<double>(() => done.Value / 2);
        var bar = new ProgressBar().Value(done).SecondValue(half);
        var zone = new DropZone("Drop").Progress(done);
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(bar, zone) });
        Assert.AreEqual((.25, .125, .25), (bar.Value, bar.SecondValue, zone.Progress));
        app.Run(() => done.Value = .5);
        Assert.AreEqual((.5, .25, .5), (bar.Value, bar.SecondValue, zone.Progress));

        // The other ways mean what they did.
        Assert.AreEqual(.75, new ProgressBar().Value(.75).Value);
        Assert.IsNull(new ProgressBar().Value((double?)null).Value);
        Assert.IsNull(new ProgressBar().Value(sure).Value);
        Assert.AreEqual(.5, new ProgressBar().Value(() => done.Value).Value);
        Assert.ThrowsExactly<ArgumentException>(static () => new ProgressBar().Value(default(Binding<double>)));
    }

    [TestMethod]
    public void Null_IsRefused()
    {
        Assert.ThrowsExactly<ArgumentNullException>(static () => new Button("Go").Width((Func<double>)null!));
    }
}
