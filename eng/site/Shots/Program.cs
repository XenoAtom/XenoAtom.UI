// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using Shots;
using XenoAtom.CommandLine;

string? raw = null;
var names = new List<string>();

var commandApp = new CommandApp("shots", "Make the pictures and the data of the website")
{
    new CommandUsage(),
    "",
    "Options:",
    new HelpOption(),
    "",
    "Commands:",
    new Command("take", "Take pictures. All of them also writes the icons and the data")
    {
        new CommandUsage(),
        "",
        "Options:",
        { "raw=", "Write PNG files to {FOLDER} too, to look at", v => raw = v },
        new HelpOption(),
        "",
        "Arguments:",
        { "<shots>*", "Names of the shots. Without one, all are taken, and files that no shot makes any more are removed", names },
        (_, _) => ValueTask.FromResult(Take())
    },
    new Command("data", "Write what the pages of the controls and the samples show besides pictures, their menus, the readmes of the demos, and the code on the front page")
    {
        new CommandUsage(),
        "",
        "Options:",
        new HelpOption(),
        (_, _) =>
        {
            WriteData();
            return ValueTask.FromResult(0);
        }
    },
    new Command("icons", "Write the icons of the samples")
    {
        new CommandUsage(),
        "",
        "Options:",
        new HelpOption(),
        (_, _) =>
        {
            SampleIcons.Write(ShotFolder.Find());
            return ValueTask.FromResult(0);
        }
    },
    "",
    "Examples:",
    "  shots take files look",
    "  shots data",
};

return await commandApp.RunAsync(args).ConfigureAwait(false);

int Take()
{
    var stopwatch = Stopwatch.StartNew();
    var unknown = names.Where(static name => ShotList.All.All(shot => shot.Name != name)).ToArray();
    if (unknown.Length > 0)
    {
        throw new CommandException($"There is no shot {string.Join(", ", unknown)}. There are: {string.Join(", ", ShotList.All.Select(static shot => shot.Name))}");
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
        return 1;
    }

    if (names.Count == 0)
    {
        SampleIcons.Write(ShotFolder.Find());
        LinkPreview.Draw().Save(LinkPreview.GetFile(ShotFolder.Find()));
        WriteData();
    }

    Console.WriteLine($"{folder.Bytes / 1024 / 1024.0:0.0} MB in all files, after {stopwatch.Elapsed.TotalSeconds:0} s");
    return 0;
}

static void WriteData()
{
    ControlData.Write(ShotFolder.Find());
    HomeShots.WriteIncludes(ShotFolder.Find());
    SampleList.Write(ShotFolder.Find());
}
