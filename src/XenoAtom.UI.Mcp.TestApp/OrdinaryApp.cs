// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Mcp.Tests;

/// <summary>An app as others write it, with the window system of a computer that has no display. It runs only when somebody puts another one in its place.</summary>
internal static class OrdinaryApp
{
    public static int Run(string kind)
    {
        Application.Run(new NoDisplay(), new ApplicationInfo { AppId = "io.xenoatom.ui.ordinary", Name = "Ordinary", KeyboardStyle = KeyboardStyle.Windows }, () =>
        {
            McpEndpoint.Start(Application.Current);
            return kind == "round" ? AgentRound.CreateWindow() : CreateWindow();
        });
        return 0;
    }

    private static Window CreateWindow()
    {
        var application = Application.Current;
        var (state, ticks, real, clicked) = (new State<string>("nothing"), new State<int>(0), new State<bool>(false), new State<int>(0));
        var timer = application.TimeProvider.CreateTimer(_ => application.Dispatcher.Post(() => ticks.Value++), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
        GC.KeepAlive(timer);
        var window = new Window("Ordinary") { Width = 500, Height = 400 };
        window.Content = new VStack(
            new TextBlock(() => state.Value).Id("state"),
            new TextBlock(() => $"{(ticks.Value > 0 ? "It ticks" : "No tick yet")}, real time {(real.Value ? "goes" : "waits")}").Id("time"),
            new Button("Wait").Id("wait").Click(async () =>
            {
                // Not with the clock of the app, as most other libraries.
                await Task.Delay(200);
                real.Value = true;
            }),
            new Button("Link").Id("link").Click(async () => state.Value = await application.Launcher!.OpenAsync(new Uri("https://example.com/a")) ? "opened" : "no program"),
            new Button("Trash").Id("trash").Click(async () => state.Value = (await application.Trash!.MoveAsync(new FileList(["/tmp/a.txt"])))[0].IsMoved ? "moved" : "not moved"),
            new Button("Open").Id("open").Click(async () => state.Value = await FileDialog.OpenAsync(window) is { } file ? $"open {file.Name}" : "canceled"),
            new Button("Second").Id("second").Click(() => application.Show(new Window("Second") { Width = 200, Height = 100, Content = new Button("Close").Id("close").Click(() => application.Windows[1].Close()) })),
            new Button(new TextBlock(() => $"Clicked {clicked.Value} times")).Id("count").Click(() => clicked.Value++),
            new TextBlock("Drop here").Id("drop").Drop((DropEvent _, FileList files) => state.Value = $"dropped {string.Join(", ", files.Select(static file => file.Name))}")).Spacing(8).Padding(16);
        return window;
    }

    private sealed class NoDisplay : IWindowPlatform
    {
        public PlatformFeatures Features => default;

        public void Start(IPlatformSink sink) => throw new InvalidOperationException("This computer has no display.");

        public IPlatformWindow Create(in WindowRequest request, IWindowSink sink) => throw new NotSupportedException();

        public void Wait(bool mayBlock) => throw new NotSupportedException();

        public void Wake()
        {
        }

        public void Dispose()
        {
        }
    }
}
