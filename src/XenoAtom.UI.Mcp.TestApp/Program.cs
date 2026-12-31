// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Testing;

if (args is ["starter", var program])
{
    // Starts the app in another process and ends as soon as this is there, as some programs do.
    var startInfo = new ProcessStartInfo("dotnet", [program, "two"]);
    using var process = Process.Start(startInfo)!;
    while (!RunningApp.Find(RunningApp.DefaultFolder).Any(app => app.ProcessId == process.Id))
    {
        Thread.Sleep(5);
    }

    return 0;
}

if (args is ["ordinary", var kind])
{
    return OrdinaryApp.Run(kind);
}

if (args is ["fail"])
{
    Console.Error.WriteLine("This app cannot start.");
    return 3;
}

using var app = new TestApplication(() =>
{
    McpEndpoint endpoint;
    if (args is ["slow"])
    {
        // The endpoint is there long before the first picture.
        endpoint = McpEndpoint.Start(Application.Current, new McpEndpointOptions { Patience = TimeSpan.FromMilliseconds(100) });
        Thread.Sleep(600);
    }
    else
    {
        endpoint = McpEndpoint.Start(Application.Current);
    }

    if (args is ["two"])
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
            new Button("Crash").Id("crash").Click(() => Crash(endpoint)),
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

void Crash(McpEndpoint endpoint)
{
    if (args is ["mute"])
    {
        // Only the endpoint goes away.
        endpoint.Dispose();
        return;
    }

    if (args is ["linger", ..])
    {
        // The system closes the pipe of a process that crashes, and the process is there for a moment longer, for example to write a dump. Its file stays.
        var path = Path.Combine(RunningApp.DefaultFolder, endpoint.App.Instance + ".json");
        var file = File.ReadAllBytes(path);
        endpoint.Dispose();
        File.WriteAllBytes(path, file);
        Thread.Sleep(args is [_, var time] ? int.Parse(time, CultureInfo.InvariantCulture) : 700);
    }

    Console.Error.WriteLine("This app has crashed.");
    Environment.Exit(4);
}
