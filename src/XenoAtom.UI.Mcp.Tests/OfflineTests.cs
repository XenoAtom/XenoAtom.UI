// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp.Offline;
using XenoAtom.UI.Mcp.Server;
using XenoAtom.UI.Mcp.Tool;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>An ordinary app without a window. Its own window system says that there is no display, so it runs only when the played one is in its place.</summary>
[TestClass]
public sealed class OfflineTests
{
    private static readonly string s_app = Path.Combine(AppContext.BaseDirectory, "XenoAtom.UI.Mcp.TestApp.dll");

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "XenoAtom.UI.Mcp.Tests", Guid.NewGuid().ToString("N"));

    public TestContext TestContext { get; set; } = null!;

    [TestCleanup]
    public void Clean()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [TestMethod]
    [Timeout(120_000)]
    public async Task AllGesturesDoTheSameAsInATest()
    {
        await using var apps = new LocalApps(_folder);
        await StartAsync(apps, new OfflineOptions(), "round");
        var app = await apps.ConnectAsync((await apps.ListAsync(TestContext.CancellationToken))[0].Key, TestContext.CancellationToken);
        await app.IntroduceAsync(new AgentRequest("Claude"), TestContext.CancellationToken);
        var start = Stopwatch.GetTimestamp();
        var text = await AgentRound.PlayAsync(app, InputPace.Person);
        TestContext.WriteLine($"The round took {Stopwatch.GetElapsedTime(start).TotalMilliseconds:0} ms.");
        Assert.AreEqual(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Round.txt")).ReplaceLineEndings("\n"), text.ReplaceLineEndings("\n"));
    }

    /// <summary>Somebody who watches sees each step of the pointer, so a gesture takes as long as in a window. Without anybody it takes no time.</summary>
    [TestMethod]
    [Timeout(120_000)]
    public async Task AFilmShowsTheWayOfThePointer()
    {
        await using var apps = new LocalApps(_folder);
        var tools = new UITools(apps, _folder);
        await StartAsync(apps, new OfflineOptions());
        var path = Path.Combine(_folder, "film.png");
        Assert.Contains("No film runs", await CallWithErrorAsync(tools, "ui_record", new { action = "save", path }));
        await CallAsync(tools, "ui_record", new { action = "film" });
        Assert.Contains("runs already", await CallWithErrorAsync(tools, "ui_record", new { action = "film" }));
        await CallAsync(tools, "ui_input", new { kind = "click", node = "#link" });
        var start = Stopwatch.GetTimestamp();
        await CallAsync(tools, "ui_input", new { kind = "click", node = "#drop" });
        await CallAsync(tools, "ui_act", new { node = "#count", action = "press" });
        Assert.IsGreaterThan(300, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        var answer = await CallAsync(tools, "ui_record", new { action = "save", path });
        TestContext.WriteLine(answer);

        // More than one picture for each click: the pointer was seen on its way. How many depends on the computer.
        var count = int.Parse(answer.Split(' ')[1], System.Globalization.CultureInfo.InvariantCulture);
        Assert.IsGreaterThan(5, count, answer);
        Assert.AreEqual(new Size32(500, 400), Bitmap.Load(path).Size);
        Assert.Contains("No film runs", await CallWithErrorAsync(tools, "ui_record", new { action = "save", path }));

        await CallAsync(tools, "ui_record", new { action = "film" });
        Assert.Contains("is filmed", await CallAsync(tools, "app_list", new { }));
        Assert.Contains("is there already", await CallWithErrorAsync(tools, "ui_record", new { action = "save", path }));
        await CallAsync(tools, "ui_record", new { action = "close" });
        Assert.DoesNotContain("is filmed", await CallAsync(tools, "app_list", new { }));

        // Nobody looks any more. The first gesture finds this out, and a second later nothing waits.
        await CallAsync(tools, "ui_input", new { kind = "click", node = "#link" });
        await Task.Delay(1100, TestContext.CancellationToken);
        start = Stopwatch.GetTimestamp();
        for (var i = 0; i < 10; i++)
        {
            await CallAsync(tools, "ui_input", new { kind = "click", node = i % 2 == 0 ? "#count" : "#link" });
        }

        var time = Stopwatch.GetElapsedTime(start).TotalMilliseconds / 10;
        TestContext.WriteLine($"{time:0} ms for a click without anybody who watches");
    }

    [TestMethod]
    [Timeout(120_000)]
    public async Task ItsLookIsAsAskedFor()
    {
        await using var apps = new LocalApps(_folder);
        var tools = new UITools(apps, _folder);
        Assert.Contains("without a window", await StartAsync(apps, new OfflineOptions { Width = 640, Height = 480, Scale = 2, IsDark = true }));
        Assert.Contains("without a window", await CallAsync(tools, "app_list", new { }));
        var look = await CallAsync(tools, "ui_look", new { });
        Assert.Contains("640", look);
        Assert.Contains("480", look);
        Assert.Contains("dark", look, StringComparison.OrdinalIgnoreCase);
        var picture = await tools.CallAsync("ui_screenshot", [], TestContext.CancellationToken);
        var image = picture!.Content.OfType<ImageContentBlock>().Single();
        Assert.AreEqual(new Size32(1280, 960), Bitmap.Decode(image.DecodedData.Span).Size);

        // The test that it writes starts the app in the same way.
        await CallAsync(tools, "ui_act", new { node = "#count", action = "press" });
        var test = await CallAsync(tools, "ui_test", new { name = "Look" });
        Assert.Contains("using XenoAtom.UI.Mcp;", test);
        Assert.Contains("[\"ordinary\", \"system\"], new OfflineOptions { Width = 640, Height = 480, Scale = 2, IsDark = true });", test);
    }

    [TestMethod]
    [Timeout(120_000)]
    public async Task WhatOnlyASystemHasIsToldOrPlayed()
    {
        await using var apps = new LocalApps(_folder);
        var tools = new UITools(apps, _folder);
        await StartAsync(apps, new OfflineOptions());

        Assert.Contains("no other program was started", await PressAsync("#link"));
        Assert.Contains("no program", await GetStateAsync());
        Assert.Contains("nothing was moved", await PressAsync("#trash"));
        Assert.Contains("not moved", await GetStateAsync());

        Assert.Contains("The app waits for no file", await CallWithErrorAsync(tools, "ui_input", new { kind = "files", files = Array.Empty<string>() }));
        Assert.Contains("answer with ui_input", await PressAsync("#open"));
        Assert.Contains("There is no file", await CallWithErrorAsync(tools, "ui_input", new { kind = "files", files = new[] { "/nowhere/a.txt" } }));
        await CallAsync(tools, "ui_input", new { kind = "files", files = new[] { s_app } });
        Assert.Contains("open XenoAtom.UI.Mcp.TestApp.dll", await GetStateAsync());
        await PressAsync("#open");
        await CallAsync(tools, "ui_input", new { kind = "files", files = Array.Empty<string>() });
        Assert.Contains("canceled", await GetStateAsync());
        await CallAsync(tools, "ui_input", new { kind = "files", node = "#drop", files = new[] { "/tmp/one.txt", "/tmp/two.txt" } });
        Assert.Contains("dropped one.txt, two.txt", await GetStateAsync());

        async Task<string> PressAsync(string node) => await CallAsync(tools, "ui_act", new { node, action = "press" });

        async Task<string> GetStateAsync() => await CallAsync(tools, "ui_get", new { node = "#state" });
    }

    [TestMethod]
    [Timeout(120_000)]
    public async Task AFunctionHasItsFileAndLine_AlsoInAnAppThatCanBecomeANativeProgram()
    {
        await using var apps = new LocalApps(_folder);
        var tools = new UITools(apps, _folder);
        await StartAsync(apps, new OfflineOptions());
        Assert.Contains("function in OrdinaryApp.cs:", await CallAsync(tools, "ui_get", new { node = "#state" }));
    }

    [TestMethod]
    [Timeout(120_000)]
    public async Task TimeGoesForTheAppAndForOthers()
    {
        await using var apps = new LocalApps(_folder);
        var tools = new UITools(apps, _folder);
        await StartAsync(apps, new OfflineOptions());
        await CallAsync(tools, "ui_act", new { node = "#wait", action = "press" });
        await CallAsync(tools, "ui_wait", new { name = "It ticks, real time goes" });
    }

    /// <summary>The keyboard goes to a new window, and back when it closes.</summary>
    [TestMethod]
    [Timeout(120_000)]
    public async Task ASecondWindowGetsTheKeyboard()
    {
        await using var apps = new LocalApps(_folder);
        var tools = new UITools(apps, _folder);
        await StartAsync(apps, new OfflineOptions());
        await CallAsync(tools, "ui_act", new { node = "#second", action = "press" });
        Assert.Contains("Second", await CallAsync(tools, "app_list", new { }));
        await CallAsync(tools, "ui_input", new { kind = "steps", steps = new object[] { new { kind = "click", node = "#close" } } });
        Assert.DoesNotContain("Second", await CallAsync(tools, "app_list", new { }));
        await CallAsync(tools, "ui_input", new { kind = "click", node = "#count" });
        await CallAsync(tools, "ui_input", new { kind = "key", key = "Enter" });
        Assert.Contains("Clicked 2 times", await CallAsync(tools, "ui_tree", new { }));
    }

    [TestMethod]
    [Timeout(120_000)]
    public async Task AWindowOnAScreenIsNoOfflineApp()
    {
        await using var apps = new LocalApps(_folder);

        // It brings its own platform and does not ask the one of the hook.
        var failed = await Assert.ThrowsExactlyAsync<UIToolException>(() => apps.StartAsync(s_app, [], configuration: null, new OfflineOptions(), TimeSpan.FromSeconds(30), TestContext.CancellationToken));
        Assert.Contains("cannot run offline", failed.Message);
        Assert.IsEmpty(await apps.ListAsync(TestContext.CancellationToken));

        // Without the option nothing is replaced.
        failed = await Assert.ThrowsExactlyAsync<UIToolException>(() => apps.StartAsync(s_app, ["ordinary", "system"], configuration: null, offline: null, TimeSpan.FromSeconds(30), TestContext.CancellationToken));
        Assert.Contains("This computer has no display.", failed.Message);
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task AProgramWithoutTheEndpointIsRefused()
    {
        await using var apps = new LocalApps(_folder);
        var program = Path.Combine(AppContext.BaseDirectory, "XenoAtom.UI.Mcp.TestApp.runtimeconfig.json");
        Assert.IsTrue(File.Exists(program));

        // A program of .NET in a folder without the package
        var folder = Directory.CreateDirectory(Path.Combine(_folder, "other")).FullName;
        File.Copy(s_app, Path.Combine(folder, "Other.dll"));
        File.Copy(program, Path.Combine(folder, "Other.runtimeconfig.json"));
        var failed = await Assert.ThrowsExactlyAsync<UIToolException>(() => apps.StartAsync(Path.Combine(folder, "Other.dll"), [], configuration: null, new OfflineOptions(), TimeSpan.FromSeconds(30), TestContext.CancellationToken));
        Assert.Contains("has no package XenoAtom.UI.Mcp", failed.Message);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ATestStartsAnAppWithoutAWindow()
    {
        using var app = RemoteApplication.Start(s_app, ["ordinary", "system"], new OfflineOptions { Width = 600 });
        app.Find("count").Click();
        Assert.IsTrue(app.Exists(Accessibility.Role.Button, "Clicked 1 times"));

        // As ui_test writes it: the button goes down where the pointer rests since another call.
        app.Find("count").Hover();
        app.PointerDown();
        app.PointerUp();
        Assert.IsTrue(app.Exists(Accessibility.Role.Button, "Clicked 2 times"));
    }

    [TestMethod]
    public void TheOptionsComeThroughTheEnvironment()
    {
        var options = new OfflineOptions { Width = 640.5, Scale = 1.25, IsDark = false, IsHighContrast = true };
        Assert.AreEqual(options, OfflineOptions.Read(options.Write()));
        Assert.AreEqual(new OfflineOptions(), OfflineOptions.Read(new OfflineOptions().Write()));
        foreach (var text in new[] { null, "", ";;;", "a;b;c;d;e;f", "0;0;0", "NaN;Infinity;1e99", "-1;5" })
        {
            Assert.AreEqual(1, OfflineOptions.Read(text).Scale, text);
        }

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new OfflineOptions { Scale = double.NaN });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new OfflineOptions { Width = 0 });
    }

    /// <summary>The clock never goes back, and a timer runs at once when the clock is moved over it.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public async Task TheClockGoesAndCanBeMoved()
    {
        using var clock = new OfflineClock();
        var ran = 0;
        using var late = clock.CreateTimer(_ => Interlocked.Increment(ref ran), null, TimeSpan.FromHours(3), Timeout.InfiniteTimeSpan);
        var before = clock.Now;
        await clock.SkipAsync(TimeSpan.FromHours(2));
        Assert.AreEqual(0, Volatile.Read(ref ran));
        await clock.SkipAsync(TimeSpan.FromHours(1));
        Assert.AreEqual(1, Volatile.Read(ref ran));
        Assert.IsGreaterThanOrEqualTo(before + TimeSpan.FromHours(3), clock.Now);

        // One that nobody moves runs by itself, also when a later one was set after it.
        var soon = new TaskCompletionSource();
        using var first = clock.CreateTimer(_ => soon.TrySetResult(), null, TimeSpan.FromMilliseconds(20), Timeout.InfiniteTimeSpan);
        using var second = clock.CreateTimer(static _ => { }, null, TimeSpan.FromHours(1), Timeout.InfiniteTimeSpan);
        await soon.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        Assert.AreEqual(TimeSpan.FromHours(1), clock.GetWait(TimeSpan.MaxValue));
        Assert.AreEqual(TimeSpan.Zero, clock.GetWait(TimeSpan.Zero));
    }

    /// <summary>A callback can wait for a later one, as with the timers of .NET, which run beside each other.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public async Task ACallbackThatWaitsHoldsNothingUp()
    {
        using var clock = new OfflineClock();
        using var hasRun = new ManualResetEventSlim();
        var waited = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var first = clock.CreateTimer(_ => waited.SetResult(hasRun.Wait(TimeSpan.FromSeconds(30))), null, TimeSpan.FromSeconds(1), Timeout.InfiniteTimeSpan);
        using var second = clock.CreateTimer(_ => hasRun.Set(), null, TimeSpan.FromSeconds(2), Timeout.InfiniteTimeSpan);
        await clock.SkipAsync(TimeSpan.FromSeconds(3));
        Assert.IsTrue(await waited.Task);
    }

    /// <summary>A dialog opens on the window thread, which knows no application, and it can be the first thing that happens. The agent hears of it nevertheless.</summary>
    [TestMethod]
    public void MessageOfTheWindowThread_GoesToTheApplication_BeforeAWindowIsThere()
    {
        using var platform = new OfflinePlatform(new OfflineOptions(), new OfflineClock());
        var sink = new CountingSink();
        platform.Start(sink);
        _ = platform.FileDialogs.ShowAsync(new FileDialogRequest(), TestContext.CancellationToken);
        Assert.AreEqual(1, sink.Posted);
    }

    private Task<string> StartAsync(LocalApps apps, OfflineOptions offline, string kind = "system")
        => apps.StartAsync(s_app, ["ordinary", kind], configuration: null, offline, TimeSpan.FromSeconds(60), TestContext.CancellationToken);

    private async Task<string> CallAsync(UITools tools, string tool, object arguments)
    {
        var (text, isError) = await CallToolAsync(tools, tool, arguments);
        Assert.IsFalse(isError, text);
        return text;
    }

    private async Task<string> CallWithErrorAsync(UITools tools, string tool, object arguments)
    {
        var (text, isError) = await CallToolAsync(tools, tool, arguments);
        Assert.IsTrue(isError, text);
        return text;
    }

    private async Task<(string Text, bool IsError)> CallToolAsync(UITools tools, string tool, object arguments)
    {
        var values = JsonSerializer.SerializeToElement(arguments).EnumerateObject().Select(static property => KeyValuePair.Create(property.Name, property.Value));
        var result = await tools.CallAsync(tool, values, TestContext.CancellationToken);
        return (ToolScope.GetText(result!), result!.IsError ?? false);
    }

    private sealed class CountingSink : IPlatformSink
    {
        public int Posted { get; private set; }

        public ApplicationInfo Application { get; } = new();

        public TimeProvider TimeProvider => TimeProvider.System;

        public void Stopping()
        {
        }

        public void SettingsChanged(in SystemSettings settings)
        {
        }

        public void Post(Action<Application> action) => Posted++;
    }
}
