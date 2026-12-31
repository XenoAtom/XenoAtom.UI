// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json;
using XenoAtom.UI.Mcp.Server;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>Which app a call without "app" means, when apps of others run on the same computer.</summary>
[TestClass]
public class OwnAppTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task TheAppThatWasStartedHere_ComesBeforeOthers()
        => Assert.Contains("connected to 2", await CallAsync("{}", new Apps([new("1", "Other"), new("2", "Mine", IsStartedHere: true), new("3", "Third")])));

    [TestMethod]
    public async Task TwoThatWereStartedHere_AreToldApart()
    {
        var text = await CallAsync("{}", new Apps([new("1", "Other"), new("2", "Mine", IsStartedHere: true), new("3", "Mine too", IsStartedHere: true)]));
        Assert.Contains("Several apps fit", text);
        Assert.DoesNotContain("\"1\"", text);
    }

    [TestMethod]
    public async Task AfterItHasEnded_NoOtherAppGetsTheCall()
    {
        var apps = new Apps([new("1", "Other")], new InspectedAppOutput("2", "Mine", "", HasEnded: true, ExitCode: 3));
        var text = await CallAsync("{}", apps);
        Assert.DoesNotContain("connected to", text);
        Assert.Contains("has ended", text);
        Assert.Contains("\"app\"", text);
        Assert.Contains("connected to 1", await CallAsync("""{ "app": "Other" }""", apps));
        Assert.Contains("the code 3", await CallAsync("{}", apps, "ui_messages"));
    }

    [TestMethod]
    [DataRow(null, null, "has ended. Nobody knows the code")]
    [DataRow(null, "It has crashed with SIGSEGV.", "has ended. It has crashed with SIGSEGV.")]
    [DataRow(139, "It has crashed with SIGSEGV.", "has ended with the code 139. It has crashed with SIGSEGV.")]
    public async Task AfterItHasEnded_TheSourceSaysHow(int? code, string? end, string expected)
    {
        var apps = new Apps([], new InspectedAppOutput("2", "Mine", "", HasEnded: true, ExitCode: code, End: end));
        foreach (var tool in new[] { "ui_messages", "app_list" })
        {
            var text = await CallAsync("{}", apps, tool);
            Assert.Contains(expected, text);
            Assert.AreEqual(end is null, text.Contains("Nobody knows", StringComparison.Ordinal));
        }
    }

    [TestMethod]
    public async Task WhileItRunsWithoutItsEndpoint_NoOtherAppGetsTheCall()
    {
        var text = await CallAsync("""{ "kind": "key", "key": "Enter" }""", new Apps([new("1", "Other")], new InspectedAppOutput("2", "Mine", "")), "ui_input");
        Assert.DoesNotContain("connected to", text);
        Assert.Contains("closed its endpoint", text);
    }

    [TestMethod]
    public async Task WhileItRunsWithoutItsEndpoint_ItsLastLinesAreTold()
    {
        var text = await CallAsync("{}", new Apps([new("1", "Other")], new InspectedAppOutput("2", "Mine", "The endpoint is closed.")), "ui_messages");
        Assert.DoesNotContain("connected to", text);
        Assert.Contains("closed its endpoint", text);
        Assert.Contains("The endpoint is closed.", text);
    }

    [TestMethod]
    public async Task WithoutOneOfItsOwn_TheOnlyAppIsMeant()
        => Assert.Contains("connected to 1", await CallAsync("{}", new Apps([new("1", "Other")])));

    [TestMethod]
    public async Task ANoteOfTheSource_StandsAfterTheApps()
    {
        var text = await CallAsync("{}", new Apps([new("1", "Other")]) { Note = "Dashboard runs too. It has no controls to read." }, "app_list");
        Assert.StartsWith("Other, app: \"1\"", text);
        Assert.Contains("\nDashboard runs too. It has no controls to read.\n", text);
    }

    [TestMethod]
    [DataRow(null, "McpEndpoint.Start")]
    [DataRow("No app runs. app_start takes the id of an app.", "app_start takes the id")]
    public async Task WithoutAnApp_TheSourceSaysHowOneStarts(string? note, string expected)
    {
        var apps = new Apps([]) { Note = note };
        foreach (var text in new[] { await CallAsync("{}", apps, "app_list"), await CallAsync("""{ "app": "Shop" }""", apps) })
        {
            Assert.Contains(expected, text);
            Assert.AreEqual(note is null, text.Contains("McpEndpoint", StringComparison.Ordinal));
        }
    }

    private async Task<string> CallAsync(string arguments, IInspectedApps apps, string tool = "ui_tree")
    {
        var result = await new UITools(apps, Path.GetTempPath()).CallAsync(tool, JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(arguments), TestContext.CancellationToken);
        return ToolScope.GetText(result!);
    }

    private sealed class Apps(IReadOnlyList<InspectedAppEntry> running, params InspectedAppOutput[] outputs) : IInspectedApps
    {
        public string? Note { get; init; }

        public Task<IReadOnlyList<InspectedAppEntry>> ListAsync(CancellationToken cancellationToken) => Task.FromResult(running);

        public Task<string?> GetNoteAsync(bool hasApps, CancellationToken cancellationToken)
        {
            Assert.AreEqual(running.Count > 0, hasApps);
            return Task.FromResult(Note);
        }

        public Task<IInspectedApp> ConnectAsync(string key, CancellationToken cancellationToken) => throw new UIToolException($"connected to {key}");

        public Task<IReadOnlyList<InspectedAppOutput>> GetOutputsAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<InspectedAppOutput>>(outputs);
    }
}
