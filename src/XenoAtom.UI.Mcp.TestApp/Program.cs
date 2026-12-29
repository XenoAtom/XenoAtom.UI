// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Testing;

if (args is ["fail"])
{
    Console.Error.WriteLine("This app cannot start.");
    return 3;
}

using var app = new TestApplication(() =>
{
    if (args is ["slow"])
    {
        // The endpoint is there long before the first picture.
        McpEndpoint.Start(Application.Current, new McpEndpointOptions { Patience = TimeSpan.FromMilliseconds(100) });
        Thread.Sleep(600);
    }
    else
    {
        McpEndpoint.Start(Application.Current);
    }

    var count = new State<int>(0);
    return new Window("Counter")
    {
        Width = 320,
        Height = 160,
        Content = new VStack(
            new TextBlock(() => $"Clicked {count.Value} times"),
            new Button("Click").Id("click").Click(() => count.Value++),
            new Button("Crash").Click(() => Environment.Exit(4))).Spacing(12).Padding(16),
    };
});

// A test that fails must not leave it behind.
var start = Stopwatch.GetTimestamp();
while (app.IsRunning && Stopwatch.GetElapsedTime(start) < TimeSpan.FromMinutes(2))
{
    app.Turn();
    Thread.Sleep(2);
}

return 0;
