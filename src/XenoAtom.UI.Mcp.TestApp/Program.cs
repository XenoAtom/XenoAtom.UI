// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Testing;

string? starterProgram = null;
string? ordinaryKind = null;
var lingerMs = 700;

var commandApp = new CommandApp("XenoAtom.UI.Mcp.TestApp", "Run an app without a window, for the tests of the MCP server")
{
    new CommandUsage(),
    "",
    "Options:",
    new HelpOption(),
    "",
    "Commands:",
    new Command("starter", "Start the app in another process, and end when it runs")
    {
        { "<program>", "Path of this program", v => starterProgram = v },
        (_, _) =>
        {
            // Starts the app in another process and ends as soon as this is there, as some programs do.
            var startInfo = new ProcessStartInfo("dotnet", [starterProgram!, "two"]);
            using var process = Process.Start(startInfo)!;
            while (!RunningApp.Find(RunningApp.DefaultFolder).Any(app => app.ProcessId == process.Id))
            {
                Thread.Sleep(5);
            }

            return ValueTask.FromResult(0);
        }
    },
    new Command("ordinary", "Run an app as people write it")
    {
        { "<kind>", "Which one", v => ordinaryKind = v },
        (_, _) => ValueTask.FromResult(OrdinaryApp.Run(ordinaryKind!))
    },
    new Command("fail", "Fail at the start")
    {
        (_, _) =>
        {
            Console.Error.WriteLine("This app cannot start.");
            return ValueTask.FromResult(3);
        }
    },
    new Command("slow", "Start the endpoint long before the first picture")
    {
        (_, _) => ValueTask.FromResult(RunCounter(mode: "slow"))
    },
    new Command("two", "Open two windows")
    {
        (_, _) => ValueTask.FromResult(RunCounter(mode: "two"))
    },
    new Command("mute", "Let Crash end only the endpoint")
    {
        (_, _) => ValueTask.FromResult(RunCounter(mode: "mute"))
    },
    new Command("linger", "Let the process live a little longer than the endpoint after Crash")
    {
        { "<milliseconds>?", "How long (default: 700)", (int v) => lingerMs = v },
        (_, _) => ValueTask.FromResult(RunCounter(mode: "linger", lingerMs))
    },
    (_, _) => ValueTask.FromResult(RunCounter())
};

return await commandApp.RunAsync(args).ConfigureAwait(false);

static int RunCounter(string? mode = null, int lingerMs = 700)
{
    using var app = new TestApplication(() =>
    {
        McpEndpoint endpoint;
        if (mode == "slow")
        {
            // The endpoint is there long before the first picture.
            endpoint = McpEndpoint.Start(Application.Current, new McpEndpointOptions { Patience = TimeSpan.FromMilliseconds(100) });
            Thread.Sleep(600);
        }
        else
        {
            endpoint = McpEndpoint.Start(Application.Current);
        }

        if (mode == "two")
        {
            Application.Current.Show(new Window("Second"));
        }

        var count = new State<int>(0);
        return new Window("Counter")
        {
            Width = 320,
            Height = 160,
            Content = new VStack(
                new TextBlock(() => $"Clicked {count.Value} times"),
                new Button("Click").Id("click").Click(() => count.Value++),
                new Button("Crash").Id("crash").Click(() => Crash(endpoint, mode, lingerMs)),
                new Button("Leave").Id("leave").Click(Application.Current.Shutdown)).Spacing(12).Padding(16),
        };
    });

    // A test that fails must not leave it behind.
    var start = Stopwatch.GetTimestamp();
    var time = TimeSpan.Zero;
    while (app.IsRunning && time < TimeSpan.FromMinutes(2))
    {
        // The clock of the app goes with the real one, so what moves comes to its end.
        var now = Stopwatch.GetElapsedTime(start);
        app.Advance(now - time);
        time = now;
        Thread.Sleep(2);
    }

    return 0;
}

static void Crash(McpEndpoint endpoint, string? mode, int lingerMs)
{
    if (mode == "mute")
    {
        // Only the endpoint goes away.
        endpoint.Dispose();
        return;
    }

    if (mode == "linger")
    {
        // The system closes the pipe of a process that crashes, and the process is there for a moment longer, for example to write a dump. Its file stays.
        var path = Path.Combine(RunningApp.DefaultFolder, endpoint.App.Instance + ".json");
        var file = File.ReadAllBytes(path);
        endpoint.Dispose();
        File.WriteAllBytes(path, file);
        File.WriteAllText(Path.ChangeExtension(path, ".lingers"), ""); // For a test that needs this moment: the connection ends before the file is back.
        Thread.Sleep(lingerMs);
    }

    Console.Error.WriteLine("This app has crashed.");
    Environment.Exit(4);
}
