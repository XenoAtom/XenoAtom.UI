// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using Measure;

// Measure <folder with the published apps> <file for the numbers> [--rounds 5] [--apps XenoAtom,Avalonia,Uno] [--gpu] [--starts 5] [--pictures <folder>]
var folder = args[0];
var file = args[1];
var rounds = int.Parse(GetOption("--rounds") ?? "1", CultureInfo.InvariantCulture);
var starts = int.Parse(GetOption("--starts") ?? "3", CultureInfo.InvariantCulture);
var apps = (GetOption("--apps") ?? "XenoAtom,Avalonia,Uno").Split(',');
var renderer = args.Contains("--gpu") ? "gpu" : "cpu";
var pictures = GetOption("--pictures");

using var writer = new StreamWriter(file, append: false);
writer.WriteLine("round;app;renderer;measure;unit;values");
var results = new Results(writer, renderer);
for (var round = 1; round <= rounds; round++)
{
    // In turns, and each round begins with another app, so what else the computer does meets all of them.
    for (var i = 0; i < apps.Length; i++)
    {
        var app = apps[(i + round - 1) % apps.Length];
        for (var start = 0; start < starts; start++)
        {
            using var run = new AppRun(folder, app, renderer == "gpu", lines: 20);
            results.Add(round, app, "first picture", "ms", run.Start());
        }

        using (var run = new AppRun(folder, app, renderer == "gpu", lines: 20))
        {
            run.Start();
            run.MeasureUse(results, round, round == 1 ? pictures : null);
        }

        using (var run = new AppRun(folder, app, renderer == "gpu", lines: 5000))
        {
            results.Add(round, app, "first picture, 5,000 lines", "ms", run.Start());
            run.MeasureLongText(results, round);
        }

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"round {round}: {app}"));
    }
}

results.Print();

string? GetOption(string name)
{
    var index = Array.IndexOf(args, name);
    return index < 0 ? null : args[index + 1];
}
