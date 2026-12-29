// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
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
}
