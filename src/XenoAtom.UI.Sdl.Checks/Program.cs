// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.CommandLine;
using XenoAtom.UI.Sdl.Checks;

// Checks the windows of SDL on the real window system, without a person. MSTest cannot do this: macOS wants windows on the main thread.
var isSoftware = false;
var useVulkan = false;
string? pictures = null;
string? appMode = null;
var names = new List<string>();
var loses = false;
var hangs = false;

var commandApp = new CommandApp("XenoAtom.UI.Sdl.Checks", "Checks SDL windows on the real window system.")
{
    new CommandUsage(),
    "",
    "Options:",
    { "software", "Draws with the CPU.", _ => isSoftware = true },
    { "vulkan", "Draws with Vulkan where the checks default to Metal.", _ => useVulkan = true },
    { "pictures=", "Saves captured pictures to {FOLDER}.", v => pictures = v },
    { "app=", "Runs an internal helper child app.", v => appMode = v, true },
    { "loses", "Simulates losing the GPU driver.", _ => loses = true, true },
    { "hang", "Hangs the UI thread after startup.", _ => hangs = true, true },
    new HelpOption(),
    "",
    "Arguments:",
    { "<checks>*", "Names of the checks to run. Omit to run all checks.", names },

    (_, _) =>
    {
        if (useVulkan)
        {
            Renderers.UseVulkan();
        }

        if (appMode is not null)
        {
            switch (appMode)
            {
                case RemoteChecks.AppArgument:
                    RemoteChecks.RunApp(isSoftware);
                    return ValueTask.FromResult(0);
                case AgentChecks.AppArgument:
                    AgentChecks.RunApp(isSoftware);
                    return ValueTask.FromResult(0);
                case OpenedChecks.AppArgument:
                    OpenedChecks.RunApp(isSoftware);
                    return ValueTask.FromResult(0);
                case DragOutChecks.AppArgument:
                    DragOutChecks.RunApp(isSoftware);
                    return ValueTask.FromResult(0);
                case DriverChecks.AppArgument:
                    DriverChecks.RunApp(loses);
                    return ValueTask.FromResult(0);
                case SignalChecks.AppArgument:
                    SignalChecks.RunApp(isSoftware, hangs);
                    return ValueTask.FromResult(0);
                default:
                    Console.Error.WriteLine($"Unknown helper app: {appMode}");
                    return ValueTask.FromResult(1);
            }
        }

        (string Name, Action<CheckOptions> Run)[] all = [.. WindowChecks.All, .. PopupChecks.All, .. WakeChecks.All, .. MenuChecks.All, .. MacSizeChecks.All, .. SelectChecks.All, .. ComboChecks.All, .. PropertyChecks.All, .. PickerChecks.All, .. PipetteChecks.All, .. ListChecks.All, .. FormChecks.All, .. ControlChecks.All, .. GaugeChecks.All, .. LatencyChecks.All, .. ProgressChecks.All, .. ScopeChecks.All, .. SpinnerChecks.All, .. ChartChecks.All, .. CanvasChecks.All, .. SceneChecks.All, .. FlowChecks.All, .. TitleChecks.All, .. KindChecks.All, .. TextChecks.All, .. RemoteChecks.All, .. SettingsAppChecks.All, .. GalleryToolChecks.All, .. InspectorChecks.All, .. CoveredChecks.All, .. AgentChecks.All, .. SignalChecks.All, .. DriverChecks.All, .. PixelChecks.All, .. BackgroundChecks.All, .. SettingsChecks.All, .. PlatformChecks.All, .. FileChecks.All, .. DragChecks.All, .. DragOutChecks.All, .. DockChecks.All, .. ActivationChecks.All, .. TaskChecks.All, .. TrashChecks.All, .. ClipboardChecks.All, .. OpenedChecks.All, .. ReaderChecks.All];
        if (names.Except(all.Select(static check => check.Name), StringComparer.OrdinalIgnoreCase).ToArray() is [_, ..] unknown)
        {
            Console.WriteLine($"There is no check {string.Join(", ", unknown)}. There are {string.Join(", ", all.Select(static check => check.Name))}.");
            return ValueTask.FromResult(2);
        }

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
                Environment.Exit(3);
            }, null, TimeSpan.FromSeconds(60), Timeout.InfiniteTimeSpan);
            try
            {
                run(new CheckOptions(name, isSoftware, pictures));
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
        return ValueTask.FromResult(failed == 0 ? 0 : 1);
    }
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
