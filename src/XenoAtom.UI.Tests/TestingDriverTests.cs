// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a test asks of its app gives the answer that the names promise.</summary>
[TestClass]
public sealed class TestingDriverTests
{
    [TestMethod]
    public void AControlThatCannotBeUsed_IsScrolledIntoView()
    {
        var list = new VStack();
        for (var i = 0; i < 50; i++)
        {
            list.Add(new TextBlock($"Line {i}"));
        }

        list.Add(new Button("Send") { IsEnabled = false });
        using var app = new TestApplication(() => new Window("Test") { Content = new ScrollViewer(list) });
        app.Window.Resize(new SizeF64(300, 200));
        var button = app.Find(Role.Button, "Send");
        Assert.IsGreaterThan(200, button.Bounds.Top);
        button.ScrollIntoView();
        Assert.IsLessThan(200, button.Bounds.Top);
        Assert.Contains("is disabled", Assert.ThrowsExactly<TestFailedException>(button.Press).Message);

        // The pointer looks for it too, for its tool tip.
        app.Find(Role.Text, "Line 0").ScrollIntoView();
        button.Hover();
        Assert.IsLessThan(200, button.Bounds.Top);
    }

    [TestMethod]
    public void AltGr_IsHeldAsTheOtherKeys()
    {
        var keys = new KeyLog { Name = "Keys" };
        using var app = TestApplication.Show(keys);
        app.Run(() => keys.Focus());
        app.HoldKeys(KeyModifiers.AltGr | KeyModifiers.Shift);
        app.PressKey(Key.E);
        app.HoldKeys(KeyModifiers.None);
        app.PressKey(Key.E);
        CollectionAssert.AreEqual(new[] { KeyModifiers.AltGr | KeyModifiers.Shift, KeyModifiers.None }, keys.Modifiers);
    }

    [TestMethod]
    public void ANameOfAWindow_FindsIt()
    {
        using var app = new TestApplication(static () => new Window("report.txt - Editor") { Name = "Editor" });
        Assert.AreEqual("Editor", app.FindWindow("Editor").Name);
        Assert.AreEqual("Editor", app.Window.Name);
    }

    [TestMethod]
    public void AnActionWithoutAnOrigin_ForgetsTheOneBefore()
    {
        var probe = new ActionProbe();
        using var app = TestApplication.Show(new Button("Go").OnClicked(probe.Acted));
        app.Find(Role.Button).Click();
        Assert.AreEqual(false, probe.IsFromProgram);
        probe.Acted();
        Assert.IsNull(probe.IsFromProgram);
        Assert.AreEqual(2, probe.Count);
    }

    private sealed class KeyLog : Visual
    {
        public List<KeyModifiers> Modifiers { get; } = [];

        protected internal override bool IsFocusable => true;

        protected internal override void OnKeyDown(ref KeyEvent e)
        {
            if (e.Key == Key.E)
            {
                Modifiers.Add(e.Modifiers);
            }
        }
    }
}
