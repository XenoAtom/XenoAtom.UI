// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Reflection;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using XenoAtom.CommandLine;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Mcp.Server;
using XenoAtom.UI.Mcp.Tool;
using XenoAtom.UI.Tools;

string? target = null;
var renderer = RendererKind.Default;

var commandApp = new CommandApp("xenoatom-ui-mcp", "Let an agent see and use the apps of XenoAtom.UI on this computer")
{
    new CommandUsage("Usage: {NAME} [options] [<command>]"),
    "Without a command it is an MCP server on the standard input and output, which an agent starts.",
    "",
    "Options:",
    new HelpOption(),
    new VersionOption(),
    "",
    "Commands:",
    new Command(InspectCommand.Name, "Open the inspector, a window that looks into a running app")
    {
        new CommandUsage(),
        "",
        "Options:",
        { "r|renderer=", $"Draw with {{RENDERER}}: {EnumWrapper<RendererKind>.Names}", (EnumWrapper<RendererKind> v) => renderer = v },
        new HelpOption(),
        "",
        "Arguments:",
        { "<target>?", "Name of a running app, number of its process, or file with a recording. Without it, the only app that runs or a list", v => target = v },
        "",
        "Examples:",
        "  xenoatom-ui-mcp inspect Counter",
        "  xenoatom-ui-mcp inspect slow.xaui-recording",
        async (_, _) => await InspectCommand.RunAsync([$"--renderer={renderer}", "--", .. target is null ? Array.Empty<string>() : [target]]).ConfigureAwait(false)
    },
    async (_, _) =>
    {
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
    }
};

return await commandApp.RunAsync(args).ConfigureAwait(false);

/// <summary>The MCP server: the tools for all applications, and those that start and stop one here.</summary>
internal static class ToolServer
{
    private const int DefaultSeconds = 120;

    /// <summary>What an agent reads when it connects, before it calls a tool. Some programs cut it after 2048 characters.</summary>
    internal const string Instructions = """
        See and drive desktop apps of XenoAtom.UI while they run. Begin with app_list or app_start, then ui_tree. After a change of the code: app_stop, app_start, and look again.

        Before you write or change code that uses XenoAtom.UI, read its skills, and not only the XML docs: they have the rules and examples that compile. Start with xenoatom-ui, then take the one for the task:
        - xenoatom-ui-data: lists, trees, grids, charts, logs, code editors
        - xenoatom-ui-windows: windows, dialogs, title bar, docking
        - xenoatom-ui-design: themes, own controls, drawing, animations, 3D scenes
        - xenoatom-ui-testing: tests, and pictures of a view without a window
        - xenoatom-ui-publish: native apps, languages, screen readers
        - xenoatom-ui-inspect: how to find a fault with these tools

        Is xenoatom-ui not in your list of skills? Then install them first. Run this in the folder of the project:
        dotnet restore
        dnx --yes --prerelease dotnet-package-skills install
        It copies the skills of the packages that the project uses to .agents/skills. For Claude Code, add: --destination .claude/skills
        Then read the file xenoatom-ui/SKILL.md there yourself, because your list can be older. It names its other files.

        You cannot run it, or may not add files? Read them in the package: skills/xenoatom-ui/SKILL.md in the folder xenoatom.ui/<version of the project> of "dotnet nuget locals global-packages --list". The ones for testing and inspect are in xenoatom.ui.testing and xenoatom.ui.mcp.
        Otherwise read the guide as Markdown: https://xenoatom.github.io/ui/llms.txt has all pages.
        """;

    /// <summary>Gets all tools, in the order in which an agent needs them.</summary>
    public static IReadOnlyList<Tool> Tools { get; } =
    [
        UITools.Tools[0],
        UITools.Create(
            "app_start",
            "Starts an app and waits for its first picture. A project is built first. When it fails, you get the last lines of its output.",
            isReadOnly: false,
            """{ "path": { "type": "string", "description": "The path of a .csproj, a program or a .dll." }, "arguments": { "type": "array", "items": { "type": "string" }, "description": "The arguments of the app." }, "configuration": { "type": "string", "description": "Of a project: Debug or Release." }, "offline": { "type": "boolean", "description": "Runs it without a window, also where there is no display. All tools work as with a window, and a gesture takes no time." }, "size": { "type": "string", "description": "Offline: the size of the first window, such as 1280x800." }, "scale": { "type": "number", "description": "Offline: the pixels in one unit. The default is 1." }, "theme": { "type": "string", "enum": ["light", "dark", "high-contrast", "high-contrast-dark"], "description": "Offline: what the user has chosen for the system. An app with a theme of its own keeps it." }, "timeout": { "type": "integer", "description": "The seconds to wait at most, with the build. The default is 120." } }""",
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
        ServerInstructions = Instructions,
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
                : await apps.StartAsync(arguments.GetRequiredText("path"), arguments.GetTexts("arguments"), arguments.GetText("configuration"), GetOffline(arguments), TimeSpan.FromSeconds(arguments.GetCount("timeout", DefaultSeconds, 3600)), cancellationToken).ConfigureAwait(false));
        }
        catch (UIToolException exception)
        {
            return UITools.CreateError(exception.Message);
        }
    }

    private static OfflineOptions? GetOffline(UIToolArguments arguments)
    {
        if (!arguments.GetFlag("offline"))
        {
            return new[] { "size", "scale", "theme" }.FirstOrDefault(arguments.Has) is { } name
                ? throw new UIToolException($"\"{name}\" is only for \"offline\": true. A window on a screen has what the user has chosen.")
                : null;
        }

        var (width, height) = arguments.GetText("size") is { } size ? ReadSize(size) : default;
        var theme = arguments.GetText("theme");
        try
        {
            return new OfflineOptions
            {
                Width = width,
                Height = height,
                Scale = arguments.GetNumber("scale") ?? 1,
                IsDark = theme is null ? null : theme.EndsWith("dark", StringComparison.Ordinal),
                IsHighContrast = theme is not null && theme.StartsWith("high-contrast", StringComparison.Ordinal),
            };
        }
        catch (ArgumentOutOfRangeException exception)
        {
            throw new UIToolException(exception.Message);
        }
    }

    private static (double? Width, double? Height) ReadSize(string text)
        => text.Split('x') is [var width, var height]
            && double.TryParse(width, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var one)
            && double.TryParse(height, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var two)
                ? (one, two)
                : throw new UIToolException($"\"size\" is a width and a height, such as 1280x800, and not \"{text}\".");
}
