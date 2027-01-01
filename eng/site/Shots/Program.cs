// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using Shots;
using XenoAtom.CommandLine;

// Without a name it takes all pictures of the website, and removes the files that no shot makes any more. --raw also writes PNG files, to look at.
// --data only writes the menu of the controls, what their pages show besides pictures, and the code on the front page, which a run without a name also does.
string? raw = null;
var dataOnly = false;
var names = new List<string>();

var commandApp = new CommandApp("shots", "Generates screenshots and control data for the website.")
{
    new CommandUsage(),
    "",
    "Options:",
    { "raw=", "Also writes raw PNG files to {FOLDER}.", v => raw = v },
    { "data", "Only writes the control menu, page data, and front-page code.", _ => dataOnly = true },
    new MutuallyExclusiveConstraint("data", "raw"),
    new HelpOption(),
    "",
    "Arguments:",
    { "<names>*", "Names of the shots to take. Omit to take all shots.", names },
    (_, _) =>
    {
        if (dataOnly)
        {
            if (names.Count > 0)
            {
                Console.Error.WriteLine("--data cannot be combined with shot names.");
                return ValueTask.FromResult(1);
            }

            ControlData.Write(ShotFolder.Find());
            HomeShots.WriteIncludes(ShotFolder.Find());
            return ValueTask.FromResult(0);
        }

        var stopwatch = Stopwatch.StartNew();
        var unknown = names.Where(static name => ShotList.All.All(shot => shot.Name != name)).ToArray();
        if (unknown.Length > 0)
        {
            Console.Error.WriteLine($"No shot has the name {string.Join(", ", unknown)}. There are: {string.Join(", ", ShotList.All.Select(static shot => shot.Name))}");
            return ValueTask.FromResult(1);
        }

        var shots = names.Count == 0 ? ShotList.All : [.. ShotList.All.Where(shot => names.Contains(shot.Name))];
        var folder = new ShotFolder(ShotFolder.Find());
        var failures = 0;
        var work = shots.SelectMany(static shot => shot.Looks.Select(look => (shot, look)));
        Parallel.ForEach(work, new ParallelOptions { MaxDegreeOfParallelism = 4 }, item =>
        {
            var begin = Stopwatch.GetTimestamp();
            try
            {
                var bytes = folder.Save(item.shot, item.look, raw);
                Console.WriteLine($"{item.shot.Name}-{item.look.Ending}: {string.Join(" + ", bytes.Select(static count => $"{count / 1024}"))} KB, {Stopwatch.GetElapsedTime(begin).TotalSeconds:0.0} s");
            }
            catch (Exception exception)
            {
                Interlocked.Increment(ref failures);
                Console.Error.WriteLine($"{item.shot.Name}-{item.look.Ending} fails: {exception}");
            }
        });

        // After a failure the list still has the pictures that were written, and no file is taken for one that is gone
        folder.WriteList(isAll: names.Count == 0 && failures == 0);
        if (failures > 0)
        {
            return ValueTask.FromResult(1);
        }

        if (names.Count == 0)
        {
            LinkPreview.Draw().Save(LinkPreview.GetFile(ShotFolder.Find()));
            ControlData.Write(ShotFolder.Find());
            HomeShots.WriteIncludes(ShotFolder.Find());
        }

        Console.WriteLine($"{folder.Bytes / 1024 / 1024.0:0.0} MB in all files, after {stopwatch.Elapsed.TotalSeconds:0} s");
        return ValueTask.FromResult(0);
    }
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
