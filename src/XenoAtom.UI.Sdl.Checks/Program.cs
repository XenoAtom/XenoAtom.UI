// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Sdl.Checks;

// Checks the windows of SDL on the real window system, without a person. MSTest cannot do this: macOS wants windows on the main thread.
// Arguments: "software" draws with the CPU, "vulkan" with the GPU and Vulkan where the checks take Metal, "--pictures folder" keeps the pictures, and all others name the checks to run.
var isSoftware = args.Contains("software");
if (args.Contains("vulkan"))
{
    Renderers.UseVulkan();
}

if (args.Contains(RemoteChecks.AppArgument))
{
    RemoteChecks.RunApp(isSoftware);
    return 0;
}

if (args.Contains(AgentChecks.AppArgument))
{
    AgentChecks.RunApp(isSoftware);
    return 0;
}

if (args.Contains(OpenedChecks.AppArgument))
{
    OpenedChecks.RunApp(isSoftware);
    return 0;
}

if (args.Contains(DragOutChecks.AppArgument))
{
    DragOutChecks.RunApp(isSoftware);
    return 0;
}

if (args.Contains(DriverChecks.AppArgument))
{
    DriverChecks.RunApp(args.Contains(DriverChecks.LosesArgument));
    return 0;
}

if (args.Contains(SignalChecks.AppArgument))
{
    SignalChecks.RunApp(isSoftware, args.Contains(SignalChecks.HangArgument));
    return 0;
}

var pictures = Array.IndexOf(args, "--pictures") is var place and >= 0 && place + 1 < args.Length ? args[place + 1] : null;
var names = args.Where((arg, i) => arg is not ("software" or "vulkan" or "--pictures") && !(i > 0 && args[i - 1] == "--pictures")).ToArray();
(string Name, Action<CheckOptions> Run)[] all = [.. WindowChecks.All, .. PopupChecks.All, .. WakeChecks.All, .. MenuChecks.All, .. MacSizeChecks.All, .. SelectChecks.All, .. ComboChecks.All, .. PropertyChecks.All, .. PickerChecks.All, .. PipetteChecks.All, .. ListChecks.All, .. FormChecks.All, .. ControlChecks.All, .. GaugeChecks.All, .. LatencyChecks.All, .. ProgressChecks.All, .. ScopeChecks.All, .. SpinnerChecks.All, .. ChartChecks.All, .. CanvasChecks.All, .. FlowChecks.All, .. TitleChecks.All, .. KindChecks.All, .. TextChecks.All, .. RemoteChecks.All, .. SettingsAppChecks.All, .. InspectorChecks.All, .. CoveredChecks.All, .. AgentChecks.All, .. SignalChecks.All, .. DriverChecks.All, .. PixelChecks.All, .. BackgroundChecks.All, .. SettingsChecks.All, .. PlatformChecks.All, .. FileChecks.All, .. DragChecks.All, .. DragOutChecks.All, .. DockChecks.All, .. ActivationChecks.All, .. TaskChecks.All, .. TrashChecks.All, .. ClipboardChecks.All, .. OpenedChecks.All, .. ReaderChecks.All];
if (names.Except(all.Select(static check => check.Name), StringComparer.OrdinalIgnoreCase).ToArray() is [_, ..] unknown)
{
    Console.WriteLine($"There is no check {string.Join(", ", unknown)}. There are {string.Join(", ", all.Select(static check => check.Name))}.");
    return 2;
}

var failed = 0;
Trace.Listeners.Add(new ConsoleTraceListener());
foreach (var (name, run) in all)
{
    if (names.Length > 0 && !names.Contains(name, StringComparer.OrdinalIgnoreCase))
    {
        continue;
    }

    var watch = Stopwatch.StartNew();
    using var hangs = new Timer(_ =>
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
return failed == 0 ? 0 : 1;
