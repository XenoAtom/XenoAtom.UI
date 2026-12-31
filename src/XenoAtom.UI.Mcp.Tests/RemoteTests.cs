// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>A test asks the same questions of an app in it and of one that runs elsewhere, and gets the same answers.</summary>
[TestClass]
public class RemoteTests
{
    private static readonly string s_app = Path.Combine(AppContext.BaseDirectory, "XenoAtom.UI.Mcp.TestApp.dll");

    [TestMethod]
    [Timeout(60_000)]
    public void OneTestRunsInBothWays()
    {
        var here = new List<string>();
        using (var app = new TestApplication(CreateWindow))
        {
            Run(app, app.PressKey, app.Type, app.FinishMotion, here);
        }

        var there = new List<string>();
        using (var host = new RemoteHost(CreateWindow))
        {
            Run(host.App, host.App.PressKey, host.App.Type, host.App.FinishMotion, there);
        }

        Assert.AreEqual(string.Join("\n\n", here), string.Join("\n\n", there));
        Assert.Contains("Saved melody.local 3 times", string.Concat(here));
    }

    private static void Run(TestScope app, Action<Key, KeyModifiers> pressKey, Action<string> type, Action finishMotion, List<string> trees)
    {
        Look();
        app.Find(Role.TextBox, "Host").Fill("melody");
        app.Find(Role.TextBox, "Host").Focus();
        pressKey(Key.End, KeyModifiers.None);
        type(".local");
        Assert.AreEqual("melody.local", app.Find(Role.TextBox, "Host").Value);
        Assert.IsTrue(app.Find(Role.TextBox, "Host").IsFocused);
        Look();
        app.Find("save").Click();
        app.Find(Role.Button, "Save").DoubleClick();
        Assert.IsFalse(app.Find(Role.Button, "Never").IsEnabled);
        Assert.ThrowsExactly<TestFailedException>(() => app.Find(Role.Button, "Never").Press());
        app.Find(Role.PasswordBox, "Password").Fill("hunter2");
        app.Find(Role.TextBox, "Host").Wheel(0, 1);
        app.Find(Role.Button, "Last").Click();
        finishMotion();
        Look();
        foreach (var node in app.FindAll(Role.Button).Concat(app.FindAll(Role.TextBox)).Concat(app.FindAll(Role.PasswordBox)))
        {
            trees.Add($"{node.Node} {node.Bounds} {node.IsVisible} {node.Node.Actions} {node.Node.IsSecret} {node.Node.Range} {node.Node.Selection}");
        }

        void Look() => trees.Add(app.GetTree());
    }

    [TestMethod]
    [Timeout(60_000)]
    public void APictureIsTheSame()
    {
        using var app = new TestApplication(CreateWindow);
        using var host = new RemoteHost(CreateWindow);
        var comparison = BitmapComparison.Compare(app.Capture(), host.App.Capture());
        Assert.IsTrue(comparison.IsEqual, $"{comparison.Regions.Count} areas differ.");

        var options = new CaptureOptions { Scale = 2, Padding = 20, Masks = [RectF64.FromSize(0, 0, 40, 40)] };
        comparison = BitmapComparison.Compare(app.Find("save").Capture(options), host.App.Find("save").Capture(options));
        Assert.IsTrue(comparison.IsEqual, $"{comparison.Regions.Count} areas differ.");
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AFailureSaysTheSame()
    {
        using var app = new TestApplication(CreateWindow);
        using var host = new RemoteHost(CreateWindow);
        foreach (var action in (Action<TestScope>[])
        [
            static app => app.Find(Role.Button, "Sav"),
            static app => app.Find(Role.Button),
            static app => app.Find(Role.Button, "Never").Press(),
            static app => app.ExpectTree("Window \"Other\""),
        ])
        {
            var here = Assert.ThrowsExactly<TestFailedException>(() => action(app));
            var there = Assert.ThrowsExactly<TestFailedException>(() => action(host.App));
            Assert.AreEqual(here.Message, there.Message);
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    public void NoSecretComesOut()
    {
        using var host = new RemoteHost(CreateWindow);
        var password = host.App.Find(Role.PasswordBox, "Password");
        password.Fill("letmein");
        var before = password.Capture();
        password.Fill("hunter2");
        Assert.AreEqual("•••••••", password.Value);
        Assert.DoesNotContain("hunter2", host.App.GetTree());
        Assert.ThrowsExactly<NotSupportedException>(() => host.App.Capture(new CaptureOptions { ShowSecrets = true }));
        Assert.IsTrue(BitmapComparison.Compare(password.Capture(), before).IsEqual, "Two secrets of the same length have the same picture.");
        var failed = Assert.ThrowsExactly<TestFailedException>(() => host.App.Type("not\nhere"));
        Assert.DoesNotContain("here", failed.Message);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void WhatOnlyATestPlatformCanDoIsSaid()
    {
        using var host = new RemoteHost(CreateWindow);
        Assert.ThrowsExactly<NotSupportedException>(() => host.App.Find<Button>());
        Assert.ThrowsExactly<NotSupportedException>(() => host.App.FindWindow("Settings").SetScale(2));
        Assert.AreEqual(new SizeF64(400, 400), host.App.FindWindow("Settings").Size);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AWindowGetsAnotherSize()
    {
        using var host = new RemoteHost(() => new Window("Settings") { Width = 400, Height = 400, MinWidth = 200, MinHeight = 200 });
        var window = host.App.FindWindow("Settings");
        window.Resize(new SizeF64(300, 500));
        Assert.AreEqual(new SizeF64(300, 500), window.Size);
        Assert.Contains("200 × 200", Assert.ThrowsExactly<TestFailedException>(() => window.Resize(new SizeF64(100, 100))).Message);
    }

    /// <summary>A tree in many pages, with a text that is larger than a message.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public void ALargeTreeComesWhole()
    {
        var text = string.Concat(Enumerable.Repeat("0123456789", 3_000));
        using var host = new RemoteHost(() => new Window("Large")
        {
            Width = 300,
            Height = 300,
            Content = new VStack([.. Enumerable.Range(0, 1_500).Select(static i => new TextBlock($"Line {i}")), new TextBlock(text), new TextBlock(text + text + text)]),
        });
        var nodes = host.App.FindAll(Role.Text);
        Assert.HasCount(1_502, nodes);
        Assert.IsTrue(host.App.Exists(Role.Text, "Line 1499"));
        Assert.IsTrue(host.App.Exists(Role.Text, text), "A text that a message can hold is whole.");
        Assert.IsTrue(host.App.Exists(Role.Text, static node => node.Name!.EndsWith('…')), "A longer one is cut.");
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AConditionCanSeeANodeGoAway()
    {
        using var host = new RemoteHost(static () =>
        {
            var isBusy = new State<bool>(true);
            return new Window("Busy")
            {
                Content = new VStack(
                    new Button("Work").Click(async () =>
                    {
                        await Task.Delay(300);
                        isBusy.Value = false;
                    }),
                    new TextBlock("Working").IsVisible(() => isBusy.Value)),
            };
        });
        host.App.Find(Role.Button).Click();
        host.App.WaitUntil(() => !host.App.Exists(Role.Text, "Working"));
        var failed = Assert.ThrowsExactly<TestFailedException>(() => host.App.WaitUntil(() => host.App.Exists(Role.Text, "Working"), TimeSpan.FromMilliseconds(50)));
        Assert.Contains("host.App.Exists(Role.Text, \"Working\")", failed.Message);
        Assert.Contains("Button \"Work\"", failed.Message);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AProgramIsStartedAndEnds()
    {
        using var app = RemoteApplication.Start(s_app);
        app.Find(Role.Button, "Click").Click();
        app.Find("click").Press();
        Assert.IsTrue(app.Exists(Role.Text, "Clicked 2 times"));
        app.Find(Role.Button, "Leave").Click();
        Assert.IsFalse(app.IsRunning);
        Assert.Contains("has ended", Assert.ThrowsExactly<TestFailedException>(app.GetTree).Message);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ACrashFailsTheTest()
    {
        using var app = RemoteApplication.Start(s_app);
        var failed = Assert.ThrowsExactly<TestFailedException>(() => app.Find(Role.Button, "Crash").Click());
        Assert.Contains("the code 4", failed.Message);
        Assert.Contains("This app has crashed.", failed.Message);
        Assert.IsFalse(app.IsRunning);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AProgramThatDoesNotStartFailsTheTest()
    {
        Assert.Contains("There is no file", Assert.ThrowsExactly<TestFailedException>(() => RemoteApplication.Start("nowhere/nothing")).Message);
        var failed = Assert.ThrowsExactly<TestFailedException>(() => RemoteApplication.Start(s_app, ["fail"]));
        Assert.Contains("This app cannot start.", failed.Message);
    }

    private static Window CreateWindow()
    {
        var host = new State<string>("localhost");
        var count = new State<int>(0);
        return new Window("Settings")
        {
            Width = 400,
            Height = 400,
            Content = new ScrollViewer(new VStack(
                new TextBox().Text(host).Name("Host"),
                new PasswordBox { Name = "Password" },
                new Button("Save").Id("save").Click(() => count.Value++),
                new Button("Never").IsEnabled(false),
                new TextBlock(() => $"Saved {host.Value} {count.Value} times"),
                new Plate { Height = 500 },
                new Button("Last")).Spacing(8).Padding(16)),
        };
    }
}
