// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.LongRuns;
using XenoAtom.UI.Sdl;
using XenoAtom.UI.Testing;

// Plays random actions for hours, and looks each minute whether something grows or stays that should be gone.
var (minutes, seed, host, file, only, stepFile, holds) = (10.0, 1, "offline", (string?)null, (string?)null, (string?)null, false);
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--minutes" when i + 1 < args.Length:
            minutes = double.Parse(args[++i], CultureInfo.InvariantCulture);
            break;
        case "--seed" when i + 1 < args.Length:
            seed = int.Parse(args[++i], CultureInfo.InvariantCulture);
            break;
        case "--file" when i + 1 < args.Length:
            file = args[++i];
            break;
        case "--world" when i + 1 < args.Length:
            only = args[++i];
            break;
        case "--steps" when i + 1 < args.Length:
            stepFile = args[++i];
            break;
        case "--hold":
            holds = true;
            break;
        case "--software" or "--vulkan" or "--metal" or "--offline":
            host = args[i][2..];
            break;
        default:
            Console.Error.WriteLine("XenoAtom.UI.LongRuns [--offline|--software|--vulkan|--metal] [--minutes 180] [--seed 1] [--world Controls] [--file numbers.csv] [--steps steps.txt] [--hold]");
            return 2;
    }
}

using var writer = file is null ? null : new StreamWriter(file);
using var steps = stepFile is null ? null : new StreamWriter(stepFile);
Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{host}, seed {seed}, {minutes} minutes"));
var run = new LongRun(TimeSpan.FromMinutes(minutes), seed, only, writer ?? Console.Out, steps, holds);
var text = new State<string>("Random actions are played in the other windows.");
if (host == "offline")
{
    using var app = new TestApplication(() => Worlds.CreateMain(text), new TestOptions { RecordFolder = null });
    return run.Play(new OfflineStage(app));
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
return result;
