// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A text that leads somewhere.</summary>
[TestClass]
public sealed class LinkTests
{
    private static readonly Uri s_guide = new("https://example.com/guide");

    [TestMethod]
    public void Link_KeepsTheContract()
    {
        ControlContract.Verify(static probe => new Link("Read the guide").OnClicked(probe.Acted), new ContractOptions { Change = static link => ((Link)link).Text = ((Link)link).Text == "Help" ? "Guide" : "Help" });
        ControlContract.Verify(static () => new Link("Read the guide", s_guide));
    }

    [TestMethod]
    public void Link_LooksLikeTimbre() => StateSheet.Capture(
        static () => new Link("Read the guide", s_guide),
        new StateSheetOptions { Scale = 1, Densities = [Density.Regular], Themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato, Theme.Nocturne with { TextScale = 2 }], Skins = [Skin.Default, new DraftSkin()] }).Verify();

    [TestMethod]
    [DataRow("https://example.com/guide")]
    [DataRow("HTTP://example.com/guide")]
    [DataRow("mailto:somebody@example.com?subject=Hello")]
    public void AnAddress_OpensWithAnotherApp(string address)
    {
        using var app = TestApplication.Show(new Link("Guide", new Uri(address)));
        app.Find(Role.Link, "Guide").Click();
        Assert.AreEqual(new Uri(address), app.System.Launcher.Links.Single());
        app.PressKey(Key.Tab);
        app.PressKey(Key.Enter);
        app.PressKey(Key.Space);
        Assert.HasCount(3, app.System.Launcher.Links);
        Assert.IsEmpty(app.FindAll(Role.Popup));
    }

    [TestMethod]
    [DataRow("file:///etc/passwd")]
    [DataRow("file:///System/Applications/Calculator.app")]
    [DataRow("ftp://example.com")]
    [DataRow("javascript:alert(1)")]
    [DataRow("data:text/html,hello")]
    [DataRow("ms-settings:privacy")]
    [DataRow("//server/share/run.exe")]
    [DataRow("guide.html")]
    public void AnotherScheme_IsNeverOpened_AndShown(string address)
    {
        var link = new Uri(address, UriKind.RelativeOrAbsolute);
        using var app = TestApplication.Show(new Link("Guide", link));
        app.Find(Role.Link).Click();
        Assert.IsEmpty(app.System.Launcher.Links);
        Assert.IsNotNull(app.Find(Role.Text, link.IsAbsoluteUri ? link.AbsoluteUri : address));
    }

    [TestMethod]
    public void WhenNothingOpensIt_TheAddressCanBeCopied()
    {
        using var app = TestApplication.Show(new Link("Guide", s_guide));
        app.System.Launcher.Answer = static _ => new ValueTask<bool>(false);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Enter);
        app.FinishMotion();
        app.Verify();
        app.Find(Role.Button, "Copy").Click();
        Assert.AreEqual(s_guide.AbsoluteUri, app.System.Clipboard.Text);
        Assert.IsEmpty(app.FindAll(Role.Button, "Copy"));
        Assert.IsTrue(app.Find(Role.Link).States.HasFlag(SemanticStates.Focused));
    }

    [TestMethod]
    public void ALateAnswer_ShowsNothing_WhenTheLinkHasGone()
    {
        var answer = new TaskCompletionSource<bool>();
        var link = new Link("Guide", s_guide);
        var stack = new VStack(link);
        using var app = TestApplication.Show(stack);
        app.System.Launcher.Answer = _ => new ValueTask<bool>(answer.Task);
        app.Find(Role.Link).Click();
        stack.Remove(link);
        app.Turn();
        app.Run(() => answer.SetResult(false));
        app.Turn();
        Assert.IsEmpty(app.FindAll(Role.Button));
    }

    [TestMethod]
    public void AHandler_DoesItInstead()
    {
        var count = 0;
        using var app = TestApplication.Show(new VStack(new Link("Log", s_guide).Click(() => count++), new Link("Nothing")));
        app.Find(Role.Link, "Log").Click();
        app.Find(Role.Link, "Nothing").Click();
        Assert.AreEqual(1, count);
        Assert.IsEmpty(app.System.Launcher.Links);
    }

    [TestMethod]
    public void WithoutAText_ItShowsTheAddress()
    {
        var link = new Link { Address = s_guide };
        using var app = TestApplication.Show(link);
        Assert.AreEqual(s_guide.AbsoluteUri, app.Find(Role.Link).Name);
        link.Text = "Guide";
        app.Turn();
        Assert.AreEqual("Guide", app.Find(Role.Link).Name);
        Assert.AreEqual(s_guide.AbsoluteUri, app.Find(Role.Link).Help);
    }
}
