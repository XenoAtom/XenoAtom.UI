// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Mcp.Server;
using XenoAtom.UI.Mcp.Tool;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>The MCP server as an agent starts it, and an app in a third process. The app has no window, so this needs no display.</summary>
[TestClass]
public class ProcessTests
{
    private static readonly string s_app = Path.Combine(AppContext.BaseDirectory, "XenoAtom.UI.Mcp.TestApp.dll");

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [Timeout(120_000)]
    public async Task TheRound()
    {
        var folder = Path.Combine(Path.GetTempPath(), "XenoAtom.UI.Mcp.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            var client = await McpClient.CreateAsync(CreateTransport(folder), cancellationToken: TestContext.CancellationToken);
            await using (client)
            {
                var instructions = client.ServerInstructions ?? "";
                Assert.Contains("Start with xenoatom-ui,", instructions);
                Assert.IsLessThanOrEqualTo(2048, instructions.Length, "Some programs cut the rest");

                var tools = await client.ListToolsAsync(cancellationToken: TestContext.CancellationToken);
                Assert.AreEqual("app_list, app_start, app_stop, ui_tree, ui_find, ui_get, ui_cells, ui_screenshot, ui_act, ui_set, ui_input, ui_look, ui_wait, ui_explain, ui_messages, ui_record, ui_test", string.Join(", ", tools.Select(static tool => tool.Name)));

                Assert.Contains("XenoAtom.UI.Mcp.TestApp runs, app:", await CallAsync(client, "app_start", new() { ["path"] = s_app }));
                Assert.Contains("Clicked 0 times", await CallAsync(client, "ui_tree", []));
                await CallAsync(client, "ui_screenshot", new() { ["keep"] = "start" });
                Assert.Contains("Clicked 1 times", await CallAsync(client, "ui_act", new() { ["node"] = "#click", ["action"] = "press" }));
                Assert.Contains("differ", await CallAsync(client, "ui_screenshot", new() { ["compare"] = "start" }));

                Assert.Contains("groups drawn again", await CallAsync(client, "ui_explain", []));

                // What was kept is still there after a restart, and the picture is the same.
                Assert.Contains("is stopped", await CallAsync(client, "app_stop", []));
                Assert.Contains("No app runs", await CallAsync(client, "app_list", []));
                await CallAsync(client, "app_start", new() { ["path"] = s_app });
                Assert.Contains("No pixel differs", await CallAsync(client, "ui_screenshot", new() { ["compare"] = "start" }));

                // An app that ends during a call, and one that does not start
                var crash = ToolTests.GetNumber(await CallAsync(client, "ui_find", new() { ["name"] = "Crash" }));
                await client.CallToolAsync("ui_act", new Dictionary<string, object?> { ["node"] = crash, ["action"] = "press" }, cancellationToken: TestContext.CancellationToken);
                var list = await CallAsync(client, "app_list", []);
                Assert.Contains("No app runs", list);
                Assert.Contains("has ended with the code", list);
                var last = await CallAsync(client, "ui_messages", []);
                Assert.Contains("has ended with the code", last);
                Assert.Contains("This app has crashed.", last);
                var result = await client.CallToolAsync("app_start", new Dictionary<string, object?> { ["path"] = s_app, ["arguments"] = new[] { "fail" } }, cancellationToken: TestContext.CancellationToken);
                Assert.AreEqual(true, result.IsError);
                Assert.Contains("the code 3", ToolScope.GetText(result));
                Assert.Contains("This app cannot start.", ToolScope.GetText(result));
            }

            Assert.IsEmpty(Directory.GetFiles(folder));
        }
        finally
        {
            Delete(folder);
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task AStartWaitsForTheFirstPicture()
    {
        var folder = Path.Combine(Path.GetTempPath(), "XenoAtom.UI.Mcp.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            await using var apps = new LocalApps(folder);
            var answer = await apps.StartAsync(s_app, ["slow"], configuration: null, offline: null, TimeSpan.FromSeconds(30), TestContext.CancellationToken);
            Assert.Contains("first picture", answer);
        }
        finally
        {
            Delete(folder);
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task TwoAppsAreToldApartAndOneCanBeKilled()
    {
        var folder = Path.Combine(Path.GetTempPath(), "XenoAtom.UI.Mcp.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            await using var apps = new LocalApps(folder);
            var tools = new UITools(apps, folder);
            await apps.StartAsync(s_app, [], configuration: null, offline: null, TimeSpan.FromSeconds(30), TestContext.CancellationToken);
            await apps.StartAsync(s_app, [], configuration: null, offline: null, TimeSpan.FromSeconds(30), TestContext.CancellationToken);
            var entries = await apps.ListAsync(TestContext.CancellationToken);
            Assert.HasCount(2, entries);
            Assert.Contains("Several apps fit", await CallAsync("{}", isError: true));
            var killed = $$"""{ "app": "{{entries[0].Key}}" }""";
            Assert.Contains("Clicked 0 times", await CallAsync(killed, isError: false));

            using (var process = Process.GetProcessById(int.Parse(entries[0].Key, CultureInfo.InvariantCulture)))
            {
                process.Kill();
                await process.WaitForExitAsync(TestContext.CancellationToken);
            }

            Assert.Contains("runs", await CallAsync(killed, isError: true));
            Assert.Contains("Clicked 0 times", await CallAsync("{}", isError: false));

            async Task<string> CallAsync(string arguments, bool isError)
            {
                using var json = JsonDocument.Parse(arguments);
                var result = await tools.CallAsync("ui_tree", json.RootElement.EnumerateObject().Select(static property => KeyValuePair.Create(property.Name, property.Value)), TestContext.CancellationToken);
                Assert.AreEqual(isError, result!.IsError ?? false, ToolScope.GetText(result));
                return ToolScope.GetText(result);
            }
        }
        finally
        {
            Delete(folder);
        }
    }

    /// <summary>The connection of an app that crashes ends before its process does. An agent that lists the apps then must not see it any more.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public async Task AnAppThatIsEndingDoesNotRunAnyMore()
    {
        var folder = Path.Combine(Path.GetTempPath(), "XenoAtom.UI.Mcp.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            await using var apps = new LocalApps(folder);
            await apps.StartAsync(s_app, ["linger"], configuration: null, offline: null, TimeSpan.FromSeconds(30), TestContext.CancellationToken);
            var key = (await apps.ListAsync(TestContext.CancellationToken))[0].Key;
            var client = await apps.ConnectAsync(key, TestContext.CancellationToken);
            var node = (await client.GetTreeAsync(new TreeQuery(), TestContext.CancellationToken)).Nodes.First(static node => node.Name == "Crash").Node;
            await Assert.ThrowsExactlyAsync<JsonRpcException>(() => client.ActAsync(new ActRequest(node, "Press"), TestContext.CancellationToken));
            Assert.IsEmpty(await apps.ListAsync(TestContext.CancellationToken));
            await Assert.ThrowsExactlyAsync<UIToolException>(() => apps.ConnectAsync(key, TestContext.CancellationToken));
        }
        finally
        {
            Delete(folder);
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task AnAppThatHasCrashedDoesNotCountForAStopWithoutAName()
    {
        var folder = Path.Combine(Path.GetTempPath(), "XenoAtom.UI.Mcp.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            await using var apps = new LocalApps(folder);
            await apps.StartAsync(s_app, [], configuration: null, offline: null, TimeSpan.FromSeconds(30), TestContext.CancellationToken);
            var key = (await apps.ListAsync(TestContext.CancellationToken))[0].Key;
            using (var process = Process.GetProcessById(int.Parse(key, CultureInfo.InvariantCulture)))
            {
                process.Kill();
                await process.WaitForExitAsync(TestContext.CancellationToken);
            }

            await apps.StartAsync(s_app, [], configuration: null, offline: null, TimeSpan.FromSeconds(30), TestContext.CancellationToken);
            Assert.Contains("is stopped", await apps.StopAsync(null));
            Assert.Contains($"{key} had ended already", await apps.StopAsync(null));
        }
        finally
        {
            Delete(folder);
        }
    }

    /// <summary>The first app is there and nobody listens at its pipe.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public async Task AnAppThatTakesNoConnectionDoesNotHoldUpOthers()
    {
        var folder = Path.Combine(Path.GetTempPath(), "XenoAtom.UI.Mcp.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            await using var apps = new LocalApps(folder);
            await apps.StartAsync(s_app, [], configuration: null, offline: null, TimeSpan.FromSeconds(30), TestContext.CancellationToken);
            var other = (await apps.ListAsync(TestContext.CancellationToken))[0].Key;
            using var process = Process.GetCurrentProcess();
            var silent = new RunningApp(Guid.NewGuid().ToString("N"), "Silent", process.Id, process.StartTime.ToUniversalTime(), "xaui-" + Guid.NewGuid().ToString("N"));
            silent.Write(folder);
            var connecting = apps.ConnectAsync(process.Id.ToString(CultureInfo.InvariantCulture), TestContext.CancellationToken);
            Assert.HasCount(2, await apps.ListAsync(TestContext.CancellationToken));
            var client = await apps.ConnectAsync(other, TestContext.CancellationToken);
            await client.GetInfoAsync(TestContext.CancellationToken);
            Assert.IsFalse(connecting.IsCompleted, "The calls to the other app did not wait for it.");
            Assert.Contains("does not take a connection", (await Assert.ThrowsExactlyAsync<UIToolException>(() => connecting)).Message);
        }
        finally
        {
            Delete(folder);
        }
    }

    /// <summary>The app has two windows and another process than the one that was started, which has ended.</summary>
    [TestMethod]
    [Timeout(60_000)]
    public async Task AnAppOfAStarterIsStopped()
    {
        var folder = Path.Combine(Path.GetTempPath(), "XenoAtom.UI.Mcp.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            await using var apps = new LocalApps(folder);
            Assert.Contains("first picture", await apps.StartAsync(s_app, ["starter", s_app], configuration: null, offline: null, TimeSpan.FromSeconds(20), TestContext.CancellationToken));
            var key = (await apps.ListAsync(TestContext.CancellationToken))[0].Key;
            Assert.AreEqual(s_app, RunningApp.Find(folder).Single().Program);
            Assert.Contains("is stopped", await apps.StopAsync(key));
            Assert.IsEmpty(await apps.ListAsync(TestContext.CancellationToken));
        }
        finally
        {
            Delete(folder);
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task TheEndOfTheToolEndsWhatItIsStarting()
    {
        var folder = Path.Combine(Path.GetTempPath(), "XenoAtom.UI.Mcp.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            var apps = new LocalApps(folder);
            var starting = apps.StartAsync(s_app, ["slow"], configuration: null, offline: null, TimeSpan.FromSeconds(30), TestContext.CancellationToken);
            while (RunningApp.Find(folder).Count == 0)
            {
                await Task.Delay(5, TestContext.CancellationToken);
            }

            await apps.DisposeAsync();
            Assert.IsEmpty(RunningApp.Find(folder));
            await Assert.ThrowsAsync<OperationCanceledException>(() => starting);
        }
        finally
        {
            Delete(folder);
        }
    }

    private static void Delete(string folder)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static StdioClientTransport CreateTransport(string folder) => new(new StdioClientTransportOptions
    {
        Name = "xenoatom-ui-mcp",
        Command = "dotnet",
        Arguments = [Path.Combine(AppContext.BaseDirectory, "XenoAtom.UI.Mcp.Tool.dll")],
        EnvironmentVariables = new Dictionary<string, string?> { [RunningApp.FolderVariable] = folder },
    });

    private async Task<string> CallAsync(McpClient client, string tool, Dictionary<string, object?> arguments)
    {
        var result = await client.CallToolAsync(tool, arguments, cancellationToken: TestContext.CancellationToken);
        var text = ToolScope.GetText(result);
        Assert.AreNotEqual(true, result.IsError, text);
        return text;
    }
}
