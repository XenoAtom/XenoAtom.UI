// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Shots;

namespace XenoAtom.UI.Site.Tests;

/// <summary>The pictures of the website show the library as it is, each page has its pictures, and none is left over.</summary>
[TestClass]
public partial class ShotTests
{
    private static readonly ShotFolder s_folder = new(ShotFolder.Find());

    [TestMethod]
    public void Pictures_ShowTheLibraryAsItIs()
    {
        var list = s_folder.ReadList();
        var old = new ConcurrentBag<string>();
        Parallel.ForEach(ShotList.All.SelectMany(static shot => shot.Looks.Select(look => (shot, look))), new ParallelOptions { MaxDegreeOfParallelism = 4 }, item =>
        {
            if (!list.TryGetValue($"{item.shot.Name}-{item.look.Ending}", out var entry) || entry.Hash != ShotFolder.Take(item.shot, item.look).Hash)
            {
                old.Add(item.shot.Name);
            }
        });

        var names = old.Distinct().Order().ToArray();
        Assert.IsEmpty(names, $"{names.Length} pictures of the website are old. Look at what changed, and take them again: dotnet run --project eng/site/Shots -c Release -- {string.Join(' ', names)}");
    }

    [TestMethod]
    public void Files_AreThoseOfTheList()
    {
        var expected = s_folder.ReadList().SelectMany(static pair => pair.Value.Files.Select(width => ShotFolder.GetFileName(pair.Key, pair.Value, width))).Order(StringComparer.Ordinal).ToArray();
        var files = Directory.EnumerateFiles(s_folder.Pictures).Select(static path => Path.GetFileName(path)).Order(StringComparer.Ordinal).ToArray();

        Assert.IsEmpty(expected.Except(files).ToArray(), $"Missing in site/img/shots: {string.Join(", ", expected.Except(files))}");
        Assert.IsEmpty(files.Except(expected).ToArray(), $"No shot makes these files of site/img/shots: {string.Join(", ", files.Except(expected))}");
    }

    [TestMethod]
    public void Pages_HaveTheirPictures()
    {
        // A page names a shot for both modes, or one look of it
        var shots = ShotList.All.SelectMany(static shot => shot.Looks.Select(look => (Name: $"{shot.Name}-{look.Ending}", Shot: shot.Name)).Append((shot.Name, Shot: shot.Name))).ToDictionary(static pair => pair.Name, static pair => pair.Shot, StringComparer.Ordinal);
        var used = GetUsed().ToArray();

        var missing = used.Where(use => !shots.ContainsKey(use.Name)).Select(static use => $"{use.Name} in {use.Page}").ToArray();
        Assert.IsEmpty(missing, $"No shot has these names: {string.Join(", ", missing)}");

        // The layout of the controls uses all of theirs
        var unused = shots.Values.Except(used.Select(use => shots.GetValueOrDefault(use.Name, ""))).Where(static name => !name.StartsWith("control-", StringComparison.Ordinal)).ToArray();
        Assert.IsEmpty(unused, $"No page shows these shots: {string.Join(", ", unused)}");
    }

    /// <summary>Finds the names of the shots in the pages, the layouts and what they include.</summary>
    private static IEnumerable<(string Name, string Page)> GetUsed()
    {
        var site = ShotFolder.Find();
        var build = Path.Join(site, ".lunet", "build");
        foreach (var path in Directory.EnumerateFiles(site, "*", SearchOption.AllDirectories).Where(path => !path.StartsWith(build, StringComparison.Ordinal) && Path.GetExtension(path) is ".md" or ".sbn-html" or ".html"))
        {
            foreach (Match match in ShotName().Matches(File.ReadAllText(path)))
            {
                yield return (match.Groups[1].Value, Path.GetRelativePath(site, path));
            }
        }
    }

    // include "shot.sbn-html" "files" …, or ../img/shots/files-dark.webp
    [GeneratedRegex("""(?:"shot\.sbn-html" "|img/shots/)([a-z0-9]+(?:-[a-z0-9]+)*?)(?:"|-(?:dark|light)\.webp)""")]
    private static partial Regex ShotName();
}
