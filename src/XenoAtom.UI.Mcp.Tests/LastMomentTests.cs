// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using XenoAtom.JsonRpc;
using XenoAtom.Reactive;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Mcp.Agents;
using XenoAtom.UI.Mcp.Tool;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>What an app tells when it ends. The last moment is what somebody looks for in a recording. And what it leaves behind.</summary>
[TestClass]
public sealed class LastMomentTests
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
    [Timeout(60_000)]
    [DataRow(false)]
    [DataRow(true)]
    public async Task WhoFollowsTheFramesGetsTheRest(bool fails)
    {
        var text = new State<string>("One");
        using var scope = new ToolScope(() => new Window("Test")
        {
            Content = new VStack(new TextBlock(() => text.Value), new Button("Fail").Click(() => throw new InvalidOperationException("This app fails."))),
        });
        var states = Follow(scope.Client, new WatchRequest(HasFrames: true), out var first);
        scope.Wait(first);

        // The next look of the app at itself comes a quarter of a second later.
        Draw(scope, () => scope.App.Run(() => text.Value = "Two"));
        var scene = scope.App.Window.SceneNumber;
        if (fails)
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => scope.App.Find(Role.Button, "Fail").Click());
        }

        var number = scope.App.Inspector.Changes.GetEntries()[^1].Number;
        scope.EndApp();

        var all = await states;
        Assert.IsTrue(all[^1].Last!.IsEnd);
        var last = all.Where(static state => state.Last is not null).Select(static state => state.Last!).ToArray();
        Assert.IsGreaterThanOrEqualTo(scene, last.Where(static page => page.Frames is not null).SelectMany(static page => page.Frames!.Frames).Max(static frame => frame.Scene));
        var changes = last.Where(static page => page.Changes is not null).SelectMany(static page => page.Changes!).ToArray();
        Assert.Contains(number, changes.Select(static change => change.Number));
        Assert.IsTrue(changes.Any(static change => change.NewValue == "\"Two\""), string.Join('\n', changes.Select(static change => change.NewValue)));
    }

    /// <summary>What the reader has got already does not come again.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public async Task TheRestOfTheFramesIsNew()
    {
        using var scope = new ToolScope(CreateWindow);
        var states = Follow(scope.Client, new WatchRequest(HasFrames: true), out var first);
        var window = scope.Wait(first).Windows[0].Window;
        Draw(scope, () => scope.App.Resize(new SizeF64(300, 200)));
        var page = scope.Wait(scope.Client.GetFramesAsync(new FrameQuery(window)));
        Draw(scope, () => scope.App.Resize(new SizeF64(400, 200)));
        scope.EndApp();
        var frames = (await states).SelectMany(static state => state.Last?.Frames?.Frames ?? []).Select(static frame => frame.Frame).ToArray();
        Assert.IsNotEmpty(frames);
        Assert.IsGreaterThan(page.Frames[^1].Frame, frames.Min());
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AWindowThatClosesTellsItsRest()
    {
        using var scope = new ToolScope(CreateWindow);
        var second = new Window("Second") { Content = new TextBlock("Second") };
        scope.App.Run(() => scope.App.Application.Show(second));
        scope.App.Turn();
        var node = scope.App.Inspector.GetNode(second).ToString();
        using var end = new CancellationTokenSource();
        var closed = new TaskCompletionSource<LastPage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var isFirst = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var following = Task.Run(async () =>
        {
            await foreach (var state in scope.Client.WatchAsync(new WatchRequest(HasFrames: true), end.Token))
            {
                isFirst.TrySetResult(true);
                if (state.Last is { } last)
                {
                    closed.TrySetResult(last);
                }
            }

            return true;
        });
        scope.Wait(isFirst.Task);
        scope.App.Run(second.Close);
        var page = scope.Wait(closed.Task);
        Assert.AreEqual(node, page.Window);
        Assert.IsNotEmpty(page.Frames!.Frames);
        end.Cancel();
        Assert.Throws<OperationCanceledException>(() => scope.Wait(following));
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task AReaderThatDoesNotReadHoldsNoAppOpen()
    {
        using var scope = new ToolScope(CreateWindow, new McpEndpointOptions());
        await using var states = scope.Client.WatchAsync(new WatchRequest(HasFrames: true)).GetAsyncEnumerator(TestContext.CancellationToken);
        Assert.IsTrue(scope.Wait(states.MoveNextAsync().AsTask()));

        // Without a limit it would wait until the time of this test is over.
        scope.EndApp();
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(false)]
    [DataRow(true)]
    public void AllConnectionsTellTheSameRun(bool hasPipe)
    {
        // Another one of the same program has another id.
        Assert.AreNotEqual(Run(), Run());

        string Run()
        {
            using var app = new TestApplication(CreateWindow);
            using var endpoint = hasPipe ? McpEndpoint.Start(app.Application, new McpEndpointOptions { Folder = _folder }) : null;
            var (first, second) = (Ask(app), Ask(app));
            Assert.AreEqual(first, second);
            Assert.AreEqual(endpoint?.App.Instance ?? first, first);
            return first;
        }

        string Ask(TestApplication application)
        {
            var (one, two) = JsonRpcMemoryTransport.CreatePair();
            application.Run(() => _ = McpEndpoint.Serve(application.Application, one));
            var connection = new JsonRpcConnection(two);
            connection.Start();
            var info = connection.GetClient<IInspectedApp>().GetInfoAsync(TestContext.CancellationToken);
            application.WaitUntil(() => info.IsCompleted);
            return info.Result.Instance;
        }
    }

    /// <summary>They wait at the same time, not one after the other: these would hold it open for twelve seconds.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public void ManyReadersThatDoNotReadHoldNoAppOpen()
    {
        using var scope = new ToolScope(CreateWindow, new McpEndpointOptions());
        for (var i = 0; i < 40; i++)
        {
            var (one, two) = JsonRpcMemoryTransport.CreatePair();
            scope.App.Run(() => _ = McpEndpoint.Serve(scope.App.Application, one));
            var connection = new JsonRpcConnection(two);
            connection.Start();
            var states = connection.GetClient<IInspectedApp>().WatchAsync(new WatchRequest(HasFrames: true)).GetAsyncEnumerator(TestContext.CancellationToken);
            Assert.IsTrue(scope.Wait(states.MoveNextAsync().AsTask()));
        }

        var start = Stopwatch.GetTimestamp();
        scope.EndApp();
        Assert.IsLessThan(8, Stopwatch.GetElapsedTime(start).TotalSeconds);
    }

    /// <summary>A reader that waits for an answer reads nothing else, and would miss the last moment.</summary>
    [TestMethod]
    [Timeout(60_000)]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AQuestionThatNobodyAnswersAnyMoreEndsWithTheApp(bool isBefore)
    {
        using var app = new TestApplication(CreateWindow);
        var reader = new InspectedApp(app.Application, new McpEndpointOptions { Patience = TimeSpan.FromMinutes(1) }, "1", AgentDesk.Get(app.Application).Join());
        Task? question = null;
        if (isBefore)
        {
            app.Application.Ending += Ask;
        }

        await using var states = reader.WatchAsync(new WatchRequest(HasFrames: true)).GetAsyncEnumerator(TestContext.CancellationToken);
        for (var first = Task.Run(() => states.MoveNextAsync().AsTask()); !first.IsCompleted;)
        {
            app.Turn();
        }

        if (!isBefore)
        {
            app.Application.Ending += Ask;
        }

        var isAnswered = false;
        app.Application.Ended += () => isAnswered = ((IAsyncResult)question!).AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(30));
        app.Dispose();
        Assert.IsTrue(isAnswered);
        var exception = Assert.ThrowsExactly<JsonRpcException>(() => question!.GetAwaiter().GetResult());
        Assert.AreEqual(JsonRpcErrorCodes.Unavailable, exception.Code);

        // The last turn of the UI thread is over, and it still takes what comes.
        void Ask()
        {
            var thread = new Thread(() => question = reader.GetChangesAsync(new ChangeQuery()));
            thread.Start();
            thread.Join();
        }
    }

    /// <summary>There is room for so many windows, and who reads nothing is told that it has not got all.</summary>
    [TestMethod]
    public void WhatHasNoRoomIsNoWholeEnd()
    {
        using var app = new TestApplication(CreateWindow);
        var watcher = Watch(app);
        CloseWindows(app, 201);
        app.Dispose();
        var pages = TakeAll(watcher);
        Assert.IsTrue(watcher.HasEnded);
        Assert.IsTrue(watcher.HasLost);
        Assert.IsTrue(pages.Exists(static page => page.Changes is { Count: > 0 }), "The changes were lost with the frames.");
    }

    /// <summary>What an app gives to the framework can fail, and its window closes as without a reader.</summary>
    [TestMethod]
    public void AFailureWhileTheRestIsReadDoesNotReachTheApp()
    {
        using var app = new TestApplication(CreateWindow);
        var watcher = Watch(app);
        app.Run(() => watcher.AddLast(Fail()));
        Assert.HasCount(1, TakeAll(watcher));
        Assert.IsTrue(watcher.HasLost);

        static IEnumerable<LastPage> Fail()
        {
            yield return new LastPage("1");
            throw new InvalidOperationException("The clock of the app fails.");
        }
    }

    [TestMethod]
    public void AWindowThatWasReloadedTellsItsRest()
    {
        var text = new State<string>("One");
        using var app = new TestApplication(() => new Window("Test") { Content = new TextBlock(() => text.Value) });
        var watcher = Watch(app);
        app.Run(() => Assert.IsTrue(HotReload.Reload(app.Application)));
        TakeAll(watcher);
        app.Run(() => text.Value = "Two");
        app.Turn();
        var window = app.Application.Windows[0];
        var (node, scene) = (app.Inspector.GetNode(window).ToString(), window.SceneNumber);
        app.Dispose();
        var last = TakeAll(watcher).Where(static page => page.Frames is not null).ToArray();
        Assert.IsNotEmpty(last);
        Assert.IsTrue(last.All(page => page.Window == node));
        Assert.AreEqual(scene, last.SelectMany(static page => page.Frames!.Frames).Max(static frame => frame.Scene));
    }

    /// <summary>A reader waits for the end of its question before it goes on with the stream.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public async Task AWaitEndsBeforeTheAppWaitsForItsReader()
    {
        using var scope = new ToolScope(CreateWindow);
        var asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reading = Task.Run(async () =>
        {
            await foreach (var state in scope.Client.WatchAsync(new WatchRequest(HasFrames: true)))
            {
                if (state.Last is { IsEnd: true })
                {
                    return true;
                }

                if (!asked.Task.IsCompleted)
                {
                    var answer = scope.Client.WaitAsync(new WaitQuery(new NodeFilter(Id: "none"), Seconds: 50));
                    asked.SetResult();
                    await Assert.ThrowsExactlyAsync<JsonRpcException>(() => answer);
                }
            }

            return false;
        });
        while (!asked.Task.IsCompleted)
        {
            scope.App.Turn();
            Thread.Sleep(1);
        }

        // The first look has not found the node, and now it waits.
        for (var i = 0; i < 50; i++)
        {
            scope.App.Turn();
            Thread.Sleep(1);
        }

        scope.EndApp();
        Assert.IsTrue(await reading);
    }

    /// <summary>Somebody who connects at the last moment follows nothing yet.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public void AQuestionOfWhoFollowsNothingEndsWithTheApp()
    {
        using var app = new TestApplication(CreateWindow);
        InspectedApp? reader = null;
        Task? question = null;
        var isAnswered = false;
        app.Run(() => reader = Create(app));
        app.Application.Ending += () =>
        {
            var thread = new Thread(() => question = reader!.GetChangesAsync(new ChangeQuery()));
            thread.Start();
            thread.Join();
        };
        app.Application.Ended += () => isAnswered = ((IAsyncResult)question!).AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(20));
        app.Dispose();
        Assert.IsTrue(isAnswered);
        Assert.AreEqual(JsonRpcErrorCodes.Unavailable, Assert.ThrowsExactly<JsonRpcException>(() => question!.GetAwaiter().GetResult()).Code);
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task WhoDoesNotFollowTheFramesGetsNoRest()
    {
        using var scope = new ToolScope(CreateWindow);
        var states = Follow(scope.Client, new WatchRequest(), out var first);
        scope.Wait(first);
        scope.EndApp();
        Assert.IsTrue((await states).TrueForAll(static state => state.Last is null));
    }

    /// <summary>A process that ends right after its app. Its last bytes are in the pipe.</summary>
    [TestMethod]
    [Timeout(60_000)]
    [DataRow("#leave", "The app has ended.")]
    [DataRow("#crash", "up to a quarter of a second")]
    public async Task ARecordingSaysWhetherItsEndIsMissing(string button, string expected)
    {
        await using var apps = new LocalApps(_folder);
        await apps.StartAsync(s_app, [], configuration: null, offline: null, TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        var app = RunningApp.Find(_folder).Single();
        using var process = Process.GetProcessById(app.ProcessId);
        var socket = PipeFile.Find(app.Pipe);
        Assert.IsTrue(socket is null || File.Exists(socket), "The test looks for the wrong file.");
        var tools = new Server.UITools(apps, _folder);
        await CallAsync(tools, "ui_record", """{ "action": "start" }""");
        await CallAsync(tools, "ui_input", """{ "kind": "click", "node": "#click" }""");
        await tools.CallAsync("ui_act", Parse($$"""{ "node": "{{button}}", "action": "press" }"""), TestContext.CancellationToken);
        var list = "";
        for (var end = Environment.TickCount64 + 20_000; !list.Contains("can still save it", StringComparison.Ordinal);)
        {
            Assert.IsLessThan(end, Environment.TickCount64, list);
            await Task.Delay(20, TestContext.CancellationToken);
            list = await CallAsync(tools, "app_list", "{}");
        }

        Assert.Contains(expected, list);

        // An app removes its files after its last moment. When it could not, the next look for the apps does it.
        await process.WaitForExitAsync(TestContext.CancellationToken);
        Assert.IsEmpty(RunningApp.Find(_folder));
        Assert.IsFalse(File.Exists(socket), "The file of the pipe is still there.");
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(false)]
    [DataRow(true)]
    public void AnEndpointLeavesNoFile(bool endsApp)
    {
        using var app = new TestApplication(CreateWindow);
        var endpoint = McpEndpoint.Start(app.Application, new McpEndpointOptions { Folder = _folder });
        var socket = PipeFile.Find(endpoint.App.Pipe);
        Assert.IsTrue(socket is null || File.Exists(socket), "The test looks for the wrong file.");
        if (endsApp)
        {
            app.Dispose();
        }
        else
        {
            endpoint.Dispose();
        }

        // It is gone at once: the process can end now.
        Assert.IsFalse(File.Exists(socket));
        Assert.IsEmpty(Directory.GetFiles(_folder));
    }

    [TestMethod]
    [Timeout(60_000)]
    public void OnlyTheFileOfAnEndpointIsRemoved()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("A pipe has no file on Windows.");
        }

        // The number of a process that nobody has, and names that others could write.
        Directory.CreateDirectory(_folder);
        var other = Path.Combine(Path.GetTempPath(), "CoreFxPipe_" + Path.GetFileName(_folder));
        File.WriteAllText(other, "");
        try
        {
            using var app = new TestApplication(CreateWindow);
            using var endpoint = McpEndpoint.Start(app.Application, new McpEndpointOptions { Folder = _folder });
            Write(Path.GetFileName(_folder));

            // Somebody listens, whatever the file says about the process.
            Write(endpoint.App.Pipe);
            Assert.AreEqual(endpoint.App.Instance, RunningApp.Find(_folder).Single().Instance);
            Assert.IsTrue(File.Exists(other));
            Assert.IsTrue(File.Exists(PipeFile.Find(endpoint.App.Pipe)));
        }
        finally
        {
            File.Delete(other);
        }

        void Write(string pipe) => new RunningApp(Guid.NewGuid().ToString("N"), "Gone", int.MaxValue, DateTime.UtcNow, pipe).Write(_folder);
    }

    private static InspectedApp Create(TestApplication app) => new(app.Application, new McpEndpointOptions { Patience = TimeSpan.FromMinutes(1) }, "1", AgentDesk.Get(app.Application).Join());

    /// <summary>Listens to an app as a stream does whose reader does not read.</summary>
    private static AppWatcher Watch(TestApplication app)
    {
        AppWatcher watcher = null!;
        app.Run(() =>
        {
            watcher = new AppWatcher(app.Application, new WatchRequest(HasFrames: true), Create(app));
            app.Inspector.Frames.Listen();
            app.Inspector.Changes.Listen();
            watcher.Start();
        });
        return watcher;
    }

    private static void CloseWindows(TestApplication app, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var window = new Window("Short") { Content = new TextBlock("Short") };
            app.Run(() => app.Application.Show(window));
            app.Turn();
            app.Run(window.Close);
        }
    }

    private static List<LastPage> TakeAll(AppWatcher watcher)
    {
        var pages = new List<LastPage>();
        while (watcher.TakeLast() is { } page)
        {
            pages.Add(page);
        }

        return pages;
    }

    /// <summary>Does something, and waits until the window thread has drawn it.</summary>
    private static void Draw(ToolScope scope, Action action)
    {
        var frames = scope.App.Inspector.Frames;
        var before = frames.CountFrames();
        action();
        for (var end = Environment.TickCount64 + 10_000; frames.CountFrames() == before;)
        {
            Assert.IsLessThan(end, Environment.TickCount64, "There was no frame.");
            scope.App.Advance(TimeSpan.FromMilliseconds(16));
            Thread.Sleep(1);
        }
    }

    private static Window CreateWindow() => new("Test") { Content = new TextBlock("Text") };

    private static Task<List<AppState>> Follow(IInspectedApp app, WatchRequest request, out Task<AppState> first)
    {
        var started = new TaskCompletionSource<AppState>(TaskCreationOptions.RunContinuationsAsynchronously);
        first = started.Task;
        return Task.Run(async () =>
        {
            var states = new List<AppState>();
            try
            {
                await foreach (var state in app.WatchAsync(request))
                {
                    states.Add(state);
                    started.TrySetResult(state);
                    if (state.Last is { IsEnd: true })
                    {
                        break;
                    }
                }
            }
            catch (JsonRpcException)
            {
                // The connection can go before the end of the stream is told.
            }

            return states;
        });
    }

    private async Task<string> CallAsync(Server.UITools tools, string tool, string arguments)
    {
        var result = await tools.CallAsync(tool, Parse(arguments), TestContext.CancellationToken);
        Assert.AreNotEqual(true, result!.IsError, ToolScope.GetText(result));
        return ToolScope.GetText(result);
    }

    private static Dictionary<string, JsonElement> Parse(string arguments)
    {
        using var json = JsonDocument.Parse(arguments);
        return json.RootElement.EnumerateObject().ToDictionary(static property => property.Name, static property => property.Value.Clone());
    }
}
