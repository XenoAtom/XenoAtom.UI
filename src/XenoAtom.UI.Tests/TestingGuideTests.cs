// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The examples of <c>doc/testing.md</c>, and what the system of the test does.</summary>
[TestClass]
public sealed class TestingGuideTests
{
    [TestMethod]
    public void AModel_NeedsNoApp()
    {
        var count = new State<int>(1);
        var text = new Computed<string>(() => $"Clicked {count.Value} times");
        count.Value++;
        Assert.AreEqual("Clicked 2 times", text.Value);
    }

    [TestMethod]
    public void AView_WithAFakeModel()
    {
        var model = new FakeNetwork { Host = "melody" };
        using var app = TestApplication.Show(CreateView(model));
        model.Host = "resolver";
        app.Turn();
        Assert.AreEqual("Host: resolver", app.Find(Role.Text).Name);

        app.Find(Role.Button, "Reset").Click();
        Assert.AreEqual("localhost", model.Host);
    }

    [TestMethod]
    public void AnApp_WithTreeAndTime()
    {
        var text = new State<string>("Ready");
        using var app = new TestApplication(() => new Window("Notes")
        {
            Content = new VStack(new TextBlock(() => text.Value), new Button("Save").Click(async () =>
            {
                text.Value = "Saving…";
                await Task.Delay(TimeSpan.FromSeconds(2), Application.Current.TimeProvider);
                text.Value = "Saved";
            })),
        });
        app.ExpectTree("""
            Window "Notes"
              …
              Button "Save"
            """);
        app.Find(Role.Button, "Save").Click();
        Assert.AreEqual("Saving…", app.Find(Role.Text).Name);
        app.Advance(TimeSpan.FromSeconds(2));
        Assert.AreEqual("Saved", app.Find(Role.Text).Name);
    }

    [TestMethod]
    public void WhatIsOnlyDrawn_CanWaitInVainToo()
    {
        using var app = new TestApplication(static () =>
        {
            var state = new AsyncState<string>(static _ => new TaskCompletionSource<string>().Task);
            return new Window("Test") { Content = new Drawn(() => state.Value.TryGetValue(out _)) };
        });
        Assert.Contains("These still load:\n  AsyncState<String>.Value", Assert.ThrowsExactly<TestFailedException>(() => app.WaitUntil(static () => false, TimeSpan.Zero)).Message);
    }

    [TestMethod]
    public void AnAppThatWaitsInVain_SaysForWhat()
    {
        var answer = new TaskCompletionSource<string>();
        using var app = new TestApplication(() =>
        {
            var host = new AsyncState<string>(_ => answer.Task);
            var line = new Computed<string>(() => host.Value.TryGetValue(out var name) ? name : "Loading…");
            var isThere = new Computed<bool>(() => host.Value.TryGetValue(out _));
            return new Window("Test") { Content = new VStack(new TextBlock(() => line.Value) { Name = "Host" }, new TextBlock(() => isThere.Value ? "yes" : "no") { Name = "IsThere" }) };
        });
        var failure = Assert.ThrowsExactly<TestFailedException>(() => app.WaitUntil(() => app.Exists(Role.Text, "melody"), TimeSpan.Zero));
        Assert.Contains("These still load:\n  AsyncState<String>.Value, read by TextBlock \"Host\"", failure.Message);
        Assert.Contains("read by TextBlock \"IsThere\"", failure.Message);
        answer.SetResult("melody");
        app.Turn();
        failure = Assert.ThrowsExactly<TestFailedException>(() => app.WaitUntil(() => false, TimeSpan.Zero));
        Assert.DoesNotContain("still load", failure.Message);
    }

    [TestMethod]
    public void System_ChangesWhileTheAppRuns()
    {
        var options = new TestOptions { SystemSettings = new SystemSettings { IsDark = false } };
        using var app = new TestApplication(
            () => new Window("Test") { Content = new TextBlock(() => Application.Current.SystemSettings is { IsDark: true, TextScale: 1.5 } ? "Dark" : $"{Application.Current.SystemSettings.IsDark}") },
            options);
        Assert.AreEqual("False", app.Find(Role.Text).Name);
        app.System.IsDark = true;
        Assert.AreEqual("True", app.Find(Role.Text).Name);
        app.System.TextScale = 1.5;
        Assert.AreEqual("Dark", app.Find(Role.Text).Name, "The other settings stay.");
        app.System.Stop();
        Assert.IsFalse(app.IsRunning);
    }

    private static VStack CreateView(FakeNetwork model) => new(
        new TextBlock(() => $"Host: {model.Host}"),
        new Button("Reset").Click(() => model.Host = "localhost"));

    private sealed class FakeNetwork
    {
        private readonly State<string> _host = new("");

        public string Host
        {
            get => _host.Value;
            set => _host.Value = value;
        }
    }

    private sealed class Drawn(Func<bool> isThere) : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(20, 20));

        protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, isThere() ? ThemeColor.Accent : ThemeColor.Well);
    }
}
