// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.CommandLine;
using XenoAtom.UI.Sdl.Checks;
using XenoAtom.UI.Tools;

// Checks the windows of SDL on the real window system, without a person. MSTest cannot do this: macOS wants windows on the main thread.
(string Name, Action<CheckOptions> Run)[] all = [.. WindowChecks.All, .. PopupChecks.All, .. WakeChecks.All, .. MenuChecks.All, .. MacSizeChecks.All, .. MacMemoryChecks.All, .. SelectChecks.All, .. ComboChecks.All, .. PropertyChecks.All, .. PickerChecks.All, .. PipetteChecks.All, .. ListChecks.All, .. FormChecks.All, .. ControlChecks.All, .. GaugeChecks.All, .. LatencyChecks.All, .. ProgressChecks.All, .. ScopeChecks.All, .. SpinnerChecks.All, .. ChartChecks.All, .. CanvasChecks.All, .. SceneChecks.All, .. FlowChecks.All, .. TitleChecks.All, .. KindChecks.All, .. TextChecks.All, .. RemoteChecks.All, .. SettingsAppChecks.All, .. GalleryToolChecks.All, .. InspectorChecks.All, .. CoveredChecks.All, .. AgentChecks.All, .. SignalChecks.All, .. DriverChecks.All, .. PixelChecks.All, .. BackgroundChecks.All, .. SettingsChecks.All, .. PlatformChecks.All, .. FileChecks.All, .. DragChecks.All, .. DragOutChecks.All, .. DockChecks.All, .. ActivationChecks.All, .. TaskChecks.All, .. TrashChecks.All, .. ClipboardChecks.All, .. OpenedChecks.All, .. ReaderChecks.All];
var renderer = RendererKind.Default;
string? pictures = null;
var names = new List<string>();
var (loses, hangs) = (false, false);

var commandApp = new CommandApp("XenoAtom.UI.Sdl.Checks", "Check real windows, without a person")
{
    new CommandUsage(),
    "",
    "Options:",
    new HelpOption(),
    "",
    "Commands:",
    new Command("run", "Run the checks")
    {
        new CommandUsage(),
        "",
        "Options:",
        { "r|renderer=", $"Draw with {{RENDERER}}: {EnumWrapper<RendererKind>.Names}", (EnumWrapper<RendererKind> v) => renderer = v },
        { "pictures=", "Write what the windows show to {FOLDER}", v => pictures = v },
        new HelpOption(),
        "",
        "Arguments:",
        { "<checks>*", "Names of the checks. Without one, all run", names },
        (_, _) => ValueTask.FromResult(Run())
    },
    new Command("list", "List the names of the checks")
    {
        new CommandUsage(),
        "",
        "Options:",
        new HelpOption(),
        (_, _) =>
        {
            Array.ForEach(all, static check => Console.WriteLine(check.Name));
            return ValueTask.FromResult(0);
        }
    },

    // Some checks start this program once more, as an app in another process.
    CreateApp(RemoteChecks.AppCommand, static isSoftware => RemoteChecks.RunApp(isSoftware)),
    CreateApp(AgentChecks.AppCommand, static isSoftware => AgentChecks.RunApp(isSoftware)),
    CreateApp(OpenedChecks.AppCommand, static isSoftware => OpenedChecks.RunApp(isSoftware)).AddRemainder("Files that the app opens"),
    CreateApp(DragOutChecks.AppCommand, static isSoftware => DragOutChecks.RunApp(isSoftware)),
    CreateApp(DriverChecks.AppCommand, _ => DriverChecks.RunApp(loses)).Add("loses-driver", "Let the driver fail after the first frame", (bool v) => loses = v),
    CreateApp(SignalChecks.AppCommand, isSoftware => SignalChecks.RunApp(isSoftware, hangs)).Add("hang", "Do not answer after the start", (bool v) => hangs = v),
    "",
    "Examples:",
    "  XenoAtom.UI.Sdl.Checks run --renderer software --pictures pictures",
    "  XenoAtom.UI.Sdl.Checks run gallery-tool inspector",
};

return await commandApp.RunAsync(args).ConfigureAwait(false);

Command CreateApp(string name, Action<bool> run) => new Command(name, "Run the app of a check") { Hidden = true }
    .Add("r|renderer=", $"Draw with {{RENDERER}}: {EnumWrapper<RendererKind>.Names}", (EnumWrapper<RendererKind> v) => renderer = v)
    .Add((_, _) =>
    {
        Renderers.Use(renderer);
        run(renderer == RendererKind.Software);
        return ValueTask.FromResult(0);
    });

int Run()
{
    if (names.Except(all.Select(static check => check.Name), StringComparer.OrdinalIgnoreCase).ToArray() is [_, ..] unknown)
    {
        throw new CommandException($"There is no check {string.Join(", ", unknown)}. The command `list` shows the names.");
    }

    Renderers.Use(renderer);
    var failed = 0;
    Trace.Listeners.Add(new ConsoleTraceListener());
    foreach (var (name, run) in all)
    {
        if (names.Count > 0 && !names.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            continue;
        }

        var watch = Stopwatch.StartNew();
        using var hangsTimer = new Timer(_ =>
        {
            Console.WriteLine($"HANGS    {name}");
            CheckRun.WriteWaiting();
            Environment.Exit(3);
        }, null, TimeSpan.FromSeconds(60), Timeout.InfiniteTimeSpan);
        try
        {
            run(new CheckOptions(name, renderer, pictures));
            Console.WriteLine($"ok       {name} ({watch.ElapsedMilliseconds} ms)");
        }
        catch (CheckSkippedException exception)
        {
            Console.WriteLine($"skipped  {name}: {exception.Message}");
        }
        catch (Exception exception)
        {
            failed++;
            Console.WriteLine($"FAILED   {name}: {exception}");
        }
    }

    Console.WriteLine(failed == 0 ? "All checks passed." : $"{failed} checks failed.");
    return failed == 0 ? 0 : 1;
}
