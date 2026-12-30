// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Reflection;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Mcp.Server;
using XenoAtom.UI.Mcp.Tool;

if (args is [InspectCommand.Name, .. var arguments])
{
    return await InspectCommand.RunAsync(arguments).ConfigureAwait(false);
}

await using var apps = new LocalApps(RunningApp.DefaultFolder);
var pictures = Path.Combine(Path.GetTempPath(), "XenoAtom.UI.pictures-" + Guid.NewGuid().ToString("N"));
var options = ToolServer.CreateOptions(apps, new UITools(apps, pictures));

// The standard output belongs to MCP. Nothing else writes to it.
var transport = new StdioServerTransport(options);
await using (transport.ConfigureAwait(false))
{
    var server = McpServer.Create(transport, options);
    await using (server.ConfigureAwait(false))
    {
        await server.RunAsync().ConfigureAwait(false);
    }
}

return 0;

/// <summary>The MCP server: the tools for all applications, and those that start and stop one here.</summary>
internal static class ToolServer
{
    private const int DefaultSeconds = 120;

    /// <summary>Gets all tools, in the order in which an agent needs them.</summary>
    public static IReadOnlyList<Tool> Tools { get; } =
    [
        UITools.Tools[0],
        UITools.Create(
            "app_start",
            "Starts an app and waits for its first picture. A project is built first. When it fails, you get the last lines of its output.",
            isReadOnly: false,
            """{ "path": { "type": "string", "description": "The path of a .csproj, a program or a .dll." }, "arguments": { "type": "array", "items": { "type": "string" }, "description": "The arguments of the app." }, "configuration": { "type": "string", "description": "Of a project: Debug or Release." }, "timeout": { "type": "integer", "description": "The seconds to wait at most, with the build. The default is 120." } }""",
            "path"),
        UITools.Create(
            "app_stop",
            "Stops an app that app_start has started. Do this before you build it again.",
            isReadOnly: false,
            """{ "app": { "type": "string", "description": "The key that app_start gave. Leave it out when you have started only one." } }"""),
        .. UITools.Tools.Skip(1),
    ];

    public static McpServerOptions CreateOptions(LocalApps apps, UITools tools) => new()
    {
        ServerInfo = new Implementation { Name = "xenoatom-ui-mcp", Version = typeof(ToolServer).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0" },
        ServerInstructions = "See and drive desktop apps of XenoAtom.UI while they run. Begin with app_list or app_start, then ui_tree. After a change of the code: app_stop, app_start, and look again.",
        Handlers = new McpServerHandlers
        {
            ListToolsHandler = static (_, _) => ValueTask.FromResult(new ListToolsResult { Tools = [.. Tools] }),
            CallToolHandler = async (request, cancellationToken) =>
            {
                tools.ClientName = request.Server.ClientInfo is { } client ? client.Title ?? client.Name : null;
                return await CallAsync(apps, tools, request.Params!, cancellationToken).ConfigureAwait(false);
            },
        },
    };

    private static async Task<CallToolResult> CallAsync(LocalApps apps, UITools tools, CallToolRequestParams call, CancellationToken cancellationToken)
    {
        if (call.Name is not ("app_start" or "app_stop"))
        {
            return await tools.CallAsync(call.Name, call.Arguments, cancellationToken).ConfigureAwait(false)
                ?? throw new McpProtocolException($"There is no tool \"{call.Name}\".", McpErrorCode.InvalidParams);
        }

        try
        {
            var arguments = new UIToolArguments(Tools.First(tool => tool.Name == call.Name).InputSchema, call.Arguments);
            return UITools.CreateAnswer(call.Name == "app_stop"
                ? await apps.StopAsync(arguments.GetText("app")).ConfigureAwait(false)
                : await apps.StartAsync(arguments.GetRequiredText("path"), arguments.GetTexts("arguments"), arguments.GetText("configuration"), TimeSpan.FromSeconds(arguments.GetCount("timeout", DefaultSeconds, 3600)), cancellationToken).ConfigureAwait(false));
        }
        catch (UIToolException exception)
        {
            return UITools.CreateError(exception.Message);
        }
    }
}
