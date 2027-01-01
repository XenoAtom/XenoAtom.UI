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
using XenoAtom.UI.Sdl.Checks;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Tools;

// Plays random actions for hours, and looks each minute whether something grows or stays that should be gone.
var (minutes, seed, renderer, file, only, stepFile, holds) = (10.0, 1, (RendererKind?)null, (string?)null, (string?)null, (string?)null, false);

var commandApp = new CommandApp("XenoAtom.UI.LongRuns", "Play random actions for hours, and look for what grows")
{
    new CommandUsage(),
    "",
    "Options:",
    { "r|renderer=", $"Play in real windows and draw with {{RENDERER}}: {EnumWrapper<RendererKind>.Names}. Without it there is no window", (EnumWrapper<RendererKind> v) => renderer = v },
    { "minutes=", "Play for {MINUTES} (default: 10)", (double v) => minutes = v, Validate.Range(0.01, 100_000) },
    { "seed=", "Choose the actions with the random {SEED} (default: 1)", (int v) => seed = v },
    { "world=", "Play only this {WORLD}, such as Files", v => only = v, Validate.OneOf([.. Worlds.All.Select(static world => world.Name)]) },
    { "numbers=", "Write the numbers of each minute to the CSV {FILE}", v => file = v },
    { "steps=", "Write what was played to {FILE}", v => stepFile = v },
    { "hold", "Keep the process after a failure, for a dump", (bool v) => holds = v },
    new HelpOption(),
    "",
    "Examples:",
    "  XenoAtom.UI.LongRuns --minutes 180 --numbers numbers.csv",
    "  XenoAtom.UI.LongRuns --renderer software --world Files",
    (_, _) =>
    {
        using var writer = file is null ? null : new StreamWriter(file);
        using var steps = stepFile is null ? null : new StreamWriter(stepFile);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{renderer?.ToString() ?? "No window"}, seed {seed}, {minutes} minutes"));
        var run = new LongRun(TimeSpan.FromMinutes(minutes), seed, only, writer ?? Console.Out, steps, holds);
        var text = new State<string>("Random actions are played in the other windows.");
        if (renderer is not { } kind)
        {
            using var app = new TestApplication(() => Worlds.CreateMain(text), new TestOptions { RecordFolder = null });
            return ValueTask.FromResult(run.Play(new OfflineStage(app)));
        }

        if (MacAnimations.LeaveOutWhileDisplaySleeps())
        {
            Console.WriteLine("The display sleeps, so the windows open and close without the animations of macOS.");
        }

        var result = 1;
        var platform = new PostingPlatform(kind.CreatePlatform());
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
