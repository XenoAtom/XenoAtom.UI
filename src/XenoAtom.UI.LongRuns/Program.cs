// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.LongRuns;
using XenoAtom.UI.Sdl;
using XenoAtom.UI.Testing;

// Plays random actions for hours, and looks each minute whether something grows or stays that should be gone.
var (minutes, seed, host, file, only, stepFile, holds) = (10.0, 1, "offline", (string?)null, (string?)null, (string?)null, false);

var commandApp = new CommandApp("XenoAtom.UI.LongRuns", "Plays random actions for hours and looks for growth or leaks.")
{
    new CommandUsage(),
    "",
    "Options:",
    { "offline", "Runs without a window (default).", _ => host = "offline" },
    { "software", "Runs in real windows drawn with the CPU.", _ => host = "software" },
    { "vulkan", "Runs in real windows drawn with Vulkan.", _ => host = "vulkan" },
    { "metal", "Runs in real windows drawn with Metal.", _ => host = "metal" },
    new MutuallyExclusiveConstraint("offline", "software", "vulkan", "metal"),
    { "minutes=", "Duration in {MINUTES} (default: 10).", (double v) => minutes = v, Validate.Positive<double>() },
    { "seed=", "Random {SEED} (default: 1).", (int v) => seed = v },
    { "world=", "Runs only the named {WORLD}.", v => only = v },
    { "file=", "Writes minute-by-minute CSV metrics to {FILE}.", v => file = v },
    { "steps=", "Writes played steps to {FILE}.", v => stepFile = v },
    { "hold", "Keeps the process alive after a failure for dump inspection.", _ => holds = true },
    new HelpOption(),
    (_, _) =>
    {
        using var writer = file is null ? null : new StreamWriter(file);
        using var steps = stepFile is null ? null : new StreamWriter(stepFile);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{host}, seed {seed}, {minutes} minutes"));
        var run = new LongRun(TimeSpan.FromMinutes(minutes), seed, only, writer ?? Console.Out, steps, holds);
        var text = new State<string>("Random actions are played in the other windows.");
        if (host == "offline")
        {
            using var app = new TestApplication(() => Worlds.CreateMain(text), new TestOptions { RecordFolder = null });
            return ValueTask.FromResult(run.Play(new OfflineStage(app)));
        }

        var result = 1;
        var platform = new PostingPlatform(host switch { "metal" => Desktop.Metal, "vulkan" => Desktop.Vulkan, _ => Desktop.Software });
        Application.Run(platform, () =>
        {
            var application = Application.Current;
            var window = Worlds.CreateMain(text);
            var player = new Thread(() =>
            {
                result = run.Play(new WindowStage(application, platform));
                application.Dispatcher.Post(application.Shutdown);
            }) { IsBackground = true, Name = "Player" };
            application.Failed += run.Fail;
            application.Dispatcher.Post(player.Start);
            return window;
        });
        return ValueTask.FromResult(result);
    }
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
