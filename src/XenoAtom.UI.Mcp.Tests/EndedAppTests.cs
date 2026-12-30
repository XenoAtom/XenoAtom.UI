// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using ModelContextProtocol.Protocol;
using XenoAtom.UI.Mcp.Server;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>An app ends while a tool looks for it. The answer says so, and never that there is nothing.</summary>
[TestClass]
public sealed class EndedAppTests
{
    [TestMethod]
    [DataRow(EndsIn.List)]
    [DataRow(EndsIn.Outputs)]
    public async Task TheListTellsTheCode(EndsIn moment)
    {
        var text = await CallAsync("app_list", moment);
        Assert.Contains("No app runs", text);
        Assert.Contains("Settings, app: \"7\", has ended with the code 3", text);
    }

    [TestMethod]
    [DataRow(EndsIn.List)]
    [DataRow(EndsIn.Outputs)]
    [DataRow(EndsIn.Connection)]
    public async Task TheMessagesTellTheCodeAndTheLastLines(EndsIn moment)
    {
        var text = await CallAsync("ui_messages", moment);
        Assert.Contains("has ended with the code 3", text);
        Assert.Contains("The last line", text);
    }

    private static async Task<string> CallAsync(string tool, EndsIn moment)
    {
        var result = await new UITools(new Apps(moment), Path.GetTempPath()).CallAsync(tool, arguments: null, CancellationToken.None);
        Assert.AreNotEqual(true, result!.IsError);
        return string.Join('\n', result.Content.OfType<TextContentBlock>().Select(static block => block.Text));
    }

    /// <summary>During which question the app ends.</summary>
    public enum EndsIn
    {
        List,
        Outputs,
        Connection,
    }

    private sealed class Apps(EndsIn moment) : IInspectedApps
    {
        private bool _hasEnded;

        public Task<IReadOnlyList<InspectedAppEntry>> ListAsync(CancellationToken cancellationToken)
        {
            _hasEnded |= moment == EndsIn.List;
            return Task.FromResult<IReadOnlyList<InspectedAppEntry>>(_hasEnded ? [] : [new InspectedAppEntry("7", "Settings", IsStartedHere: true)]);
        }

        public Task<IInspectedApp> ConnectAsync(string key, CancellationToken cancellationToken)
        {
            _hasEnded = true;
            throw new UIToolException("It does not run any more.");
        }

        public Task<IReadOnlyList<InspectedAppOutput>> GetOutputsAsync(CancellationToken cancellationToken)
        {
            _hasEnded |= moment == EndsIn.Outputs;
            return Task.FromResult<IReadOnlyList<InspectedAppOutput>>([new InspectedAppOutput("7", "Settings", _hasEnded ? "The last line" : "", _hasEnded, _hasEnded ? 3 : null)]);
        }
    }
}
