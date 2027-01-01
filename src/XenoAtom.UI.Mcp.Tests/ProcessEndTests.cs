// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Mcp.Server;
using XenoAtom.UI.Mcp.Tool;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>What a tool and a test say when a process ends, or only its endpoint.</summary>
[TestClass]
public sealed class ProcessEndTests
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

    /// <summary>The starter has ended well before, and its code says nothing about the app.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public void ACrashBehindAStarterFailsTheTest()
    {
        using var app = RemoteApplication.Start(s_app, ["starter", s_app]);
        var failed = Assert.ThrowsExactly<TestFailedException>(() => app.Find(Role.Button, "Crash").Click());
        Assert.Contains("nobody knows", failed.Message);
        Assert.IsFalse(app.IsRunning);
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task ACrashBehindAStarterHasNoCode()
    {
        await using var apps = new LocalApps(_folder);
        await PressCrashAsync(apps, await StartAsync(apps, "starter", s_app));
        Assert.IsEmpty(await apps.ListAsync(TestContext.CancellationToken));
        var list = ToolScope.GetText((await new UITools(apps, _folder).CallAsync("app_list", new Dictionary<string, JsonElement>(), TestContext.CancellationToken))!);
        Assert.Contains("has ended", list);
        Assert.DoesNotContain("the code 0", list);
    }

    /// <summary>The app has closed its endpoint and goes on, so it has to be stopped, and somebody can ask for its output at the same time.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public async Task AnAppWithoutItsEndpointIsStopped()
    {
        await using var apps = new LocalApps(_folder);
        var key = await StartAsync(apps, "mute");
        await PressCrashAsync(apps, key);
        using var process = Process.GetProcessById(int.Parse(key, CultureInfo.InvariantCulture));
        var outputs = Enumerable.Range(0, 20).Select(_ => apps.GetOutputsAsync(TestContext.CancellationToken)).ToArray();
        Assert.Contains("is stopped", await apps.StopAsync(key));
        await Task.WhenAll(outputs);
        Assert.IsTrue(process.HasExited);
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task TheOutputsAreInTheOrderOfTheirStart()
    {
        await using var apps = new LocalApps(_folder);
        var keys = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            keys.Add(await StartAsync(apps));
        }

        Assert.AreSequenceEqual(keys, (await apps.GetOutputsAsync(TestContext.CancellationToken)).Select(static output => output.Key));
    }

    /// <summary>The first app ends only after the other one has answered, so who asks for the other one does not wait for it.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public async Task AnAppThatIsEndingDoesNotHoldUpOthers()
    {
        var isAnswered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var apps = new LocalApps(_folder)
        {
            WaitForEndAsync = async (id, _) =>
            {
                await isAnswered.Task;
                using var process = Process.GetProcessById(id);
                process.Kill();
                process.WaitForExit();
                return true;
            },
        };
        var ending = await StartAsync(apps, "linger", "30000");
        var other = await StartAsync(apps);
        await PressCrashAsync(apps, ending);
        await WaitForLingerAsync();
        var list = apps.ListAsync(TestContext.CancellationToken);
        await (await apps.ConnectAsync(other, TestContext.CancellationToken)).GetInfoAsync(TestContext.CancellationToken);
        Assert.IsFalse(list.IsCompleted, "The list waits for the end of the first app, and the call to the other one does not.");
        isAnswered.SetResult();
        Assert.AreEqual(other, (await list).Single().Key);
    }

    /// <summary>The process is still there when the tool looks for the apps, and gone when the tool wants to wait for its end.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public async Task AnAppThatEndsWhileTheToolLooksIsNotInTheList()
    {
        await using var apps = new LocalApps(_folder)
        {
            WaitForEndAsync = static (id, _) =>
            {
                using var process = Process.GetProcessById(id);
                process.Kill();
                process.WaitForExit();
                return Task.FromResult(true);
            },
        };
        await PressCrashAsync(apps, await StartAsync(apps, "linger", "30000"));
        await WaitForLingerAsync();
        Assert.IsEmpty(await apps.ListAsync(TestContext.CancellationToken));
    }

    /// <summary>When the tool ends, its connections hear of it a moment before the start does. This is not the time limit of the start.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public Task AStartWhoseConnectionIsCanceledFirstIsCanceled()
        => Assert.ThrowsAsync<OperationCanceledException>(() => AppProcess.StartAsync(
            _folder,
            s_app,
            [],
            configuration: null,
            offline: null,
            TimeSpan.FromSeconds(30),
            static (_, _) => throw new OperationCanceledException(),
            TestContext.CancellationToken));

    /// <summary>One app ends and another one starts between two questions of the tool.</summary>
    [TestMethod]
    public async Task TheMessagesAreOfOneApp()
    {
        var tools = new UITools(new ChangingApps(), _folder);
        var text = ToolScope.GetText((await tools.CallAsync("ui_messages", new Dictionary<string, JsonElement>(), TestContext.CancellationToken))!);
        Assert.Contains("The last line of 1", text);
        Assert.DoesNotContain("connected to 2", text);
    }

    private async Task<string> StartAsync(LocalApps apps, params string[] arguments)
    {
        var before = await apps.ListAsync(TestContext.CancellationToken);
        await apps.StartAsync(s_app, arguments, configuration: null, offline: null, TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        return (await apps.ListAsync(TestContext.CancellationToken)).Single(app => before.All(other => other.Key != app.Key)).Key;
    }

    /// <summary>Its connection is lost, whatever the app does then.</summary>
    private async Task PressCrashAsync(LocalApps apps, string key)
    {
        var client = await apps.ConnectAsync(key, TestContext.CancellationToken);
        var node = (await client.GetTreeAsync(new TreeQuery(), TestContext.CancellationToken)).Nodes.First(static node => node.Name == "Crash").Node;
        try
        {
            await client.ActAsync(new ActRequest(node, "Press"), TestContext.CancellationToken);
        }
        catch (JsonRpcException)
        {
        }
    }

    /// <summary>Waits until the process has its file again. Its connection ends a moment before, and without the file no list knows the app.</summary>
    private async Task WaitForLingerAsync()
    {
        while (!Directory.EnumerateFiles(_folder, "*.lingers").Any())
        {
            await Task.Delay(5, TestContext.CancellationToken);
        }
    }

    private sealed class ChangingApps : IInspectedApps
    {
        private int _asked;

        public Task<IReadOnlyList<InspectedAppEntry>> ListAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<InspectedAppEntry>>([_asked++ == 0 ? new InspectedAppEntry("1", "One", IsStartedHere: true) : new InspectedAppEntry("2", "Two")]);

        public Task<IInspectedApp> ConnectAsync(string key, CancellationToken cancellationToken) => throw new UIToolException($"connected to {key}");

        public Task<IReadOnlyList<InspectedAppOutput>> GetOutputsAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<InspectedAppOutput>>([new InspectedAppOutput("1", "One", "The last line of 1")]);
    }
}
