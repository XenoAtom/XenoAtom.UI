// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Shots;
using XenoAtom.Drawing;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Site.Tests;

/// <summary>The pictures of the website show the library as it is, each page has its pictures, and none is left over.</summary>
[TestClass]
public partial class ShotTests
{
    private static readonly ShotFolder s_folder = new(ShotFolder.Find());

    [TestMethod]
    public void Pictures_ShowTheLibraryAsItIs()
    {
        var (list, colors) = (s_folder.ReadList(), s_folder.ReadColors());
        var old = new ConcurrentBag<string>();
        Parallel.ForEach(ShotList.All.SelectMany(static shot => shot.Looks.Select(look => (shot, look))), new ParallelOptions { MaxDegreeOfParallelism = 4 }, item =>
        {
            var name = $"{item.shot.Name}-{item.look.Ending}";
            var now = ShotFolder.Take(item.shot, item.look);
            if (!list.TryGetValue(name, out var entry) || (entry.Width, entry.Height) != (now.Entry.Width, now.Entry.Height) || entry.Moves != now.Entry.Moves || !entry.Files.SequenceEqual(now.Entry.Files)
                || !colors.TryGetValue(name, out var before) || !ShotColors.AreSame(ShotColors.Read(before.Colors), now.Colors))
            {
                old.Add(item.shot.Name);
            }
        });

        var names = old.Distinct().Order().ToArray();
        Assert.IsEmpty(names, $"{names.Length} pictures of the website are old. Look at what changed, and take them again: dotnet run --project eng/site/Shots -c Release -- take {string.Join(' ', names)}");
    }

    [TestMethod]
    public void LinkPreview_ShowsTheLibraryAsItIs()
        => Assert.IsTrue(ShotColors.AreSame(ShotColors.Get(Bitmap.Load(LinkPreview.GetFile(ShotFolder.Find()))), ShotColors.Get(LinkPreview.Draw())), "The picture beside a link is old. Take all pictures again: dotnet run --project eng/site/Shots -c Release -- take");

    [TestMethod]
    public void AColorOfTheTheme_IsFound_AndARoundingIsNot()
    {
        var shot = ShotList.All.First(static shot => shot.Name == "control-button");
        var usual = Take(Color.FromSrgb(0, 0x67, 0xE6));

        Assert.IsTrue(ShotColors.AreSame(ShotColors.Read(ShotColors.Write(usual)), usual));
        Assert.IsTrue(ShotColors.AreSame([.. usual.Select(static value => (byte)Math.Min(255, value + 1))], usual), "Another version of XenoAtom.Drawing rounds to the other side.");
        Assert.IsFalse(ShotColors.AreSame(Take(Color.FromSrgb(0, 0x6C, 0xEB)), usual), "The accent differs by 5 of 255.");

        byte[] Take(Color accent) => ShotFolder.Take(shot, new ShotLook("test", Theme.Aubade.WithAccent(accent))).Colors;
    }

    [TestMethod]
    public void AnotherForm_IsFound()
    {
        var usual = Draw("Clicked 3 times", hasLine: true, Icons.Check);

        Assert.IsFalse(ShotColors.AreSame(Draw("Clicked 5 times", hasLine: true, Icons.Check), usual), "One digit is another one.");
        Assert.IsFalse(ShotColors.AreSame(Draw("Clicked 3 times", hasLine: false, Icons.Check), usual), "A thin line is gone.");
        Assert.IsFalse(ShotColors.AreSame(Draw("Clicked 3 times", hasLine: true, null), usual), "A faint icon is gone.");

        static byte[] Draw(string text, bool hasLine, IconData? icon)
        {
            Visual CreateLine() => hasLine ? new Rule { Width = 320, Height = 1 } : new VStack { Width = 320, Height = 1 };
            using var app = new TestApplication(() => new Window("Test")
            {
                Width = 360,
                Height = 120,
                FrameKind = WindowFrameKind.None,
                Content = new VStack(new TextBlock(text), CreateLine(), new Icon(icon) { Color = ThemeColor.InkFaint, Width = 10, Height = 10 }) { Spacing = 12 },
                Background = Colors.White,
            });
            app.Window.Use(Theme.Aubade);
            return ShotColors.Get(app.Capture());
        }
    }

    [TestMethod]
    public void Files_AreThoseOfTheList()
    {
        var expected = s_folder.ReadList().SelectMany(static pair => ShotFolder.GetFileNames(pair.Key, pair.Value)).Order(StringComparer.Ordinal).ToArray();
        var files = Directory.EnumerateFiles(s_folder.Pictures).Select(static path => Path.GetFileName(path)).Order(StringComparer.Ordinal).ToArray();

        Assert.IsEmpty(expected.Except(files).ToArray(), $"Missing in site/img/shots: {string.Join(", ", expected.Except(files))}");
        Assert.IsEmpty(files.Except(expected).ToArray(), $"No shot makes these files of site/img/shots: {string.Join(", ", files.Except(expected))}");

        var colors = s_folder.ReadColors();
        var others = s_folder.ReadList().Where(pair => colors[pair.Key].Hash != s_folder.GetHash(pair.Key, pair.Value)).Select(static pair => pair.Key).ToArray();
        Assert.IsEmpty(others, $"The program for the pictures has not written these files as they are: {string.Join(", ", others)}");
    }

    [TestMethod]
    public void Pages_HaveTheirPictures()
    {
        // A page names a shot for both modes, or one look of it
        var shots = ShotList.All.SelectMany(static shot => shot.Looks.Select(look => (Name: $"{shot.Name}-{look.Ending}", Shot: shot.Name)).Append((shot.Name, Shot: shot.Name))).ToDictionary(static pair => pair.Name, static pair => pair.Shot, StringComparer.Ordinal);
        var used = GetUsed()
            .Concat(ScreenShots.Screens.Select(static screen => (Name: screen.Shot, Page: "ScreenShots.cs")))
            .Concat(SampleList.All.Select(static sample => (Name: sample.Shot, Page: "SampleList.cs"))).ToArray();

        var missing = used.Where(use => !shots.ContainsKey(use.Name)).Select(static use => $"{use.Name} in {use.Page}").ToArray();
        Assert.IsEmpty(missing, $"No shot has these names: {string.Join(", ", missing)}");

        // The layout of the controls uses all of theirs
        var unused = shots.Values.Except(used.Select(use => shots.GetValueOrDefault(use.Name, ""))).Where(static name => !name.StartsWith("control-", StringComparison.Ordinal)).ToArray();
        Assert.IsEmpty(unused, $"No page shows these shots: {string.Join(", ", unused)}");
    }

    /// <summary>Finds the names of the shots in the pages, the layouts and what they include, in the readme and in the docs.</summary>
    private static IEnumerable<(string Name, string Page)> GetUsed()
    {
        var site = ShotFolder.Find();
        var build = Path.Join(site, ".lunet", "build");
        foreach (var path in Directory.EnumerateFiles(site, "*", SearchOption.AllDirectories).Where(path => !path.StartsWith(build, StringComparison.Ordinal) && Path.GetExtension(path) is ".md" or ".sbn-html" or ".html")
            .Concat(Directory.EnumerateFiles(Path.Join(site, "..", "doc"), "*.md")).Append(Path.Join(site, "..", "readme.md")))
        {
            foreach (Match match in ShotName().Matches(File.ReadAllText(path)))
            {
                yield return (match.Groups[1].Value, Path.GetRelativePath(site, path));
            }
        }
    }

    // include "shot.sbn-html" "files" …, or ../img/shots/files-dark.webp, or ../img/shots/look-draft-800.webp
    [GeneratedRegex("""(?:"shot\.sbn-html" "(?=[a-z0-9-]+")|img/shots/(?=[a-z0-9-]+\.webp))([a-z0-9]+(?:-[a-z0-9]+)*?)(?:-(?:dark|light))?(?:-\d{3,4})?(?:"|\.webp)""")]
    private static partial Regex ShotName();
}
