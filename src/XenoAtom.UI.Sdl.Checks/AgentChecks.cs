// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Mcp.Tests;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>An agent uses an app with its pointer. In a real window it does the same as without one.</summary>
internal static class AgentChecks
{
    /// <summary>The argument with which this program is the app, with its window on the screen.</summary>
    public const string AppArgument = "agent-app";

    // The group keeps the numbers among the parts.
    private static readonly Regex s_number = new("([0-9]+)");

    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("agent", DoesTheSameAsWithoutAWindow), ("agent-offline", NeedsNoDisplay), ("agent-pointer", IsSeenAndGoes)];

    public static void RunApp(bool isSoftware) => Application.Run(Renderers.Create(isSoftware), static () =>
    {
        McpEndpoint.Start(Application.Current);
        return AgentRound.CreateWindow();
    });

    private static void DoesTheSameAsWithoutAWindow(CheckOptions options) => Run(options, async (run, window, app) =>
    {
        if (!run.User.CanActivate)
        {
            // Wayland gives the clipboard only to the window with the keyboard, and the agent copies a text.
            throw new CheckSkippedException("The window cannot become active here.");
        }

        await PlayAsync(app, window.Scale);
        await run.ShowsItsScene(window);
        var picture = (await AppInspector.Get(window.Application!).RenderAsync(new PictureRequest { Target = window.GetNodeRef() })).Bitmap!;
        if (window.Scale == 1)
        {
            run.AreSame(Bitmap.Load(Path.Combine(AppContext.BaseDirectory, "Round.png")), picture, "round");
        }
    });

    /// <summary>The same app with the same platform for a screen, where there is none.</summary>
    private static void NeedsNoDisplay(CheckOptions options)
    {
        string[] displays = ["DISPLAY", "WAYLAND_DISPLAY"];
        var values = Array.ConvertAll(displays, Environment.GetEnvironmentVariable);
        var folder = Directory.CreateTempSubdirectory("xaui-offline-").FullName;
        try
        {
            Array.ForEach(displays, static name => Environment.SetEnvironmentVariable(name, null));
            Task.Run(async () =>
            {
                JsonRpcConnection? connection = null;
                var app = await AppProcess.StartAsync(
                    folder, typeof(AgentChecks).Assembly.Location, options.IsSoftware ? ["--app", AppArgument, "--software"] : ["--app", AppArgument], configuration: null, new OfflineOptions(), TimeSpan.FromMinutes(1),
                    async (running, token) => (connection ??= await running.ConnectAsync(token)).GetClient<IInspectedApp>(), CancellationToken.None);
                try
                {
                    await PlayAsync(connection!.GetClient<IInspectedApp>());
                }
                finally
                {
                    await connection!.DisposeAsync();
                    await app.StopAsync();
                }
            }).GetAwaiter().GetResult();
        }
        finally
        {
            for (var i = 0; i < displays.Length; i++)
            {
                Environment.SetEnvironmentVariable(displays[i], values[i]);
            }

            Directory.Delete(folder, recursive: true);
        }
    }

    private static async Task PlayAsync(IInspectedApp app, double scale = 1)
    {
        var actual = (await AgentRound.PlayAsync(app, InputPace.Person, OperatingSystem.IsMacOS() ? "System" : "Control")).ReplaceLineEndings("\n").Split('\n');
        var expected = (await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Round.txt"))).ReplaceLineEndings("\n").Split('\n');
        var same = actual.Zip(expected).TakeWhile(lines => IsSame(lines.First, lines.Second)).Count();
        if (same < actual.Length || same < expected.Length)
        {
            var gesture = actual.Take(same + 1).Last(static line => !line.StartsWith(' '));
            throw new CheckFailedException($"After \"{gesture}\", line {same + 1} is {actual.ElementAtOrDefault(same)}, and without a window {expected.ElementAtOrDefault(same)}.");
        }

        // The text was written at 100 %. At another scale the edges go to other pixels, so a number can be another one by 1.
        bool IsSame(string line, string other)
        {
            if (line == other || scale == 1)
            {
                return line == other;
            }

            var (parts, others) = (s_number.Split(line), s_number.Split(other));
            return parts.Length == others.Length && parts.Zip(others).All(static pair => pair.First == pair.Second
                || (int.TryParse(pair.First, CultureInfo.InvariantCulture, out var one) && int.TryParse(pair.Second, CultureInfo.InvariantCulture, out var two) && Math.Abs(one - two) <= 1));
        }
    }

    private static void IsSeenAndGoes(CheckOptions options) => Run(options, async (run, window, app) =>
    {
        await app.IntroduceAsync(new AgentRequest("Claude"));
        await app.InputAsync(new InputRequest(InputKind.Hover, "#rest", Pace: InputPace.Now));
        await run.Settle();
        var expected = (await AppInspector.Get(window.Application!).RenderAsync(new PictureRequest { Target = window.GetNodeRef() })).Bitmap!;
        await app.InputAsync(new InputRequest(InputKind.Click, "#name"));
        if (run.User.TakePicture(window) is { } seen)
        {
            run.Keep(seen, "agent");
            CheckRun.IsTrue(!BitmapComparison.Compare(expected, seen, tolerance: 4).IsEqual, "The pointer is seen in the window.");
        }

        // It fades, and then the window is at rest. The keyboard is in a button, because a caret blinks, and nobody knows how often on a slow computer.
        await app.InputAsync(new InputRequest(InputKind.Click, "#count"));
        await Task.Delay(TimeSpan.FromSeconds(3.5));
        await run.Settle();
        await run.ShowsItsScene(window);
        var frames = run.Platform.GetFrames(window);
        await Task.Delay(TimeSpan.FromSeconds(1.5));
        CheckRun.IsTrue(run.Platform.GetFrames(window) == frames, $"{run.Platform.GetFrames(window) - frames} frames at rest");
    });

    private static void Run(CheckOptions options, Func<CheckRun, Window, IInspectedApp, Task> script) => CheckRun.Start(options, AgentRound.CreateWindow, async (run, window) =>
    {
        var (one, two) = JsonRpcMemoryTransport.CreatePair();
        await using var endpoint = McpEndpoint.Serve(window.Application!, one, new McpEndpointOptions());
        await using var agent = new JsonRpcConnection(two);
        agent.Start();
        await script(run, window, agent.GetClient<IInspectedApp>());
    });
}
