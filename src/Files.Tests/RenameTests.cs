// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Tests;

namespace Files.Tests;

/// <summary>Several files get other names at once.</summary>
[TestClass]
public sealed class RenameTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void NamesThatOthersHaveNow_AreFreeInTime(bool isReal)
    {
        using var bench = WorkBench.Create(isReal).With("a=1", "b=2", "c=3", "d/x=4", "e=5");
        var before = bench.GetAll();

        // Two change their names, three go round, and each one goes to the next number.
        foreach (var (names, expected) in new[]
        {
            ("a>b b>a", "a=2 b=1 c=3 d/x=4 e=5"),
            ("a>b b>c c>a", "a=3 b=1 c=2 d/x=4 e=5"),
            ("a>b b>c c>f", "b=1 c=2 d/x=4 e=5 f=3"),
            ("a>b b>d d>a c>c", "a/x=4 b=1 c=3 d=2 e=5"),
            ("e>z a>e", "b=2 c=3 d/x=4 e=1 z=5"),
        })
        {
            var run = bench.Do(new FileRenames(Parse(bench, names)).Run);
            bench.AssertAll(expected.Split(' '));
            bench.Undo(run);
            bench.AssertAll(before);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhenOneNameIsNotPossible_NothingChanges(bool isReal)
    {
        using var bench = WorkBench.Create(isReal).With("a=1", "b=2", "c=3", "d/x=4", "link->c");
        var before = bench.GetAll();
        foreach (var (names, message) in new[]
        {
            ("a>c b>z", "c is there already"),
            ("a>link b>z", "link is there already"),
            ("a>c b>z c>c", "Two files would be called c"),
            ("a>z b>z", "Two files would be called z"),
            ("a>z b>x/y", "no /"),
            ("a>z b>", "Write a name"),
            ("a>z q>y", "q is not there any more"),
            ("d>z d/x>y", "x is in d, which gets another name too"),
        })
        {
            var run = bench.Fail(new FileRenames(Parse(bench, names)).Run, message);
            Assert.IsEmpty(run.Steps, names);
            bench.AssertAll(before);
        }

        // A link gets another name, and what it leads to does not.
        bench.Undo(bench.Do(new FileRenames(Parse(bench, "link>c c>link")).Run));
        bench.AssertAll(before);
    }

    [TestMethod]
    public void AnErrorInTheMiddle_OrACancel_GivesAllTheirOldNames()
    {
        foreach (var isCancel in new[] { false, true })
        {
            for (var at = 1; at <= 5; at++)
            {
                using var bench = WorkBench.Create(isReal: false).With("a=1", "b=2", "c=3", "d=4");
                var before = bench.GetAll();
                var count = 0;
                bench.Disk.OnStep = (step, _) =>
                {
                    if (step == "Rename" && ++count == at)
                    {
                        if (!isCancel)
                        {
                            throw new IOException("The disk is tired.");
                        }

                        bench.Cancel.Cancel();
                    }
                };
                var (run, error) = bench.Try(new FileRenames(Parse(bench, "a>b b>c c>a d>z")).Run);
                if (isCancel && at == 5)
                {
                    // The last one was on its way.
                    Assert.IsNull(error);
                    continue;
                }

                Assert.IsTrue(isCancel ? error is OperationCanceledException : error is FileException { Message: "The disk is tired. Nothing was renamed." }, $"{at}: {error}");
                Assert.IsEmpty(run.Steps);
                bench.AssertAll(before);
            }
        }
    }

    [TestMethod]
    public void WhenAFileCannotGoBack_TheUserHearsWhichOne_AndUndoTriesAgain()
    {
        using var bench = WorkBench.Create(isReal: false).With("a=1", "b=2", "c=3");
        var before = bench.GetAll();
        var count = 0;
        bench.Disk.OnStep = (step, _) =>
        {
            if (step == "Rename" && ++count is 3 or 4)
            {
                throw new IOException("The disk is tired.");
            }
        };
        var run = bench.Fail(new FileRenames(Parse(bench, "a>x b>y c>z")).Run, "b is called y now");
        bench.AssertAll("x=1", "y=2", "c=3");
        Assert.HasCount(2, run.Steps);
        bench.Undo(run);
        bench.AssertAll(before);
    }

    [TestMethod]
    [DataRow("a=1 B=2", "a>b B>A", "A=2 b=1")]
    [DataRow("a=1 B=2", "a>A B>b", "A=1 b=2")]
    [DataRow("a= B= c=", "a>b B>C c>A", "A= b= C=")]
    [DataRow("a=1 B=2", "a>b", null)]
    [DataRow("a=1 c=2", "a>x c>X", null)]
    public void OnADiskThatSeesNoDifferenceBetweenAAndB_TheNamesAreRight(string files, string names, string? expected)
    {
        using var bench = WorkBench.Create(isReal: false);
        bench.Disk.AddDisk("loose", isCaseSensitive: false);
        bench.With([.. files.Split(' ').Select(static file => $"loose/{file}")]);
        var before = bench.GetAll();
        var changes = Parse(bench, string.Join(' ', names.Split(' ').Select(static name => $"loose/{name}")));
        if (expected is null)
        {
            Assert.IsEmpty(bench.Fail(new FileRenames(changes).Run, "is there already").Steps);
        }
        else
        {
            var run = bench.Do(new FileRenames(changes).Run);
            bench.AssertAll([.. expected.Split(' ').Select(static file => $"loose/{file}")]);
            bench.Undo(run);
        }

        bench.AssertAll(before);
    }

    [TestMethod]
    [DataRow(1, false)]
    [DataRow(2, false)]
    [DataRow(3, true)]
    public void RandomNames_AreRight_AndBackAgain(int seed, bool isLoose)
    {
        var random = new Random(seed);
        for (var round = 0; round < 200; round++)
        {
            using var bench = WorkBench.Create(isReal: false);
            bench.Disk.AddDisk("disk", isCaseSensitive: !isLoose);
            var all = Enumerable.Range(0, 12).Select(static i => $"{(char)('a' + i)}").ToArray();
            random.Shuffle(all);
            var files = all[..random.Next(1, 9)];
            bench.With([.. files.Select(static name => $"disk/{name}={name}")]);
            var before = bench.GetAll();
            random.Shuffle(all);
            var changes = files.Take(random.Next(1, files.Length + 1)).Select((name, i) => (Old: name, New: isLoose && random.Next(2) == 0 ? all[i].ToUpperInvariant() : all[i])).ToArray();
            var staying = files.Except(changes.Select(static change => change.Old)).ToArray();
            var (run, error) = bench.Try(new FileRenames([.. changes.Select(change => (bench.Get($"disk/{change.Old}"), change.New))]).Run);
            if (changes.Any(change => staying.Contains(change.New, isLoose ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)))
            {
                Assert.IsInstanceOfType<FileException>(error);
                bench.AssertAll(before);
                continue;
            }

            Assert.IsNull(error, $"{string.Join(' ', changes)}: {error}");
            bench.AssertAll([.. changes.Select(static change => $"disk/{change.New}={change.Old}"), .. staying.Select(static name => $"disk/{name}={name}")]);
            if (run.Steps.Count > 0)
            {
                bench.Undo(run);
            }

            bench.AssertAll(before);
        }
    }

    [TestMethod]
    public void TenThousandNames_NeedNoneOfTheOthers()
    {
        using var bench = WorkBench.Create(isReal: false);
        for (var i = 0; i < 10_000; i++)
        {
            bench.Disk.AddFile($"{i:00000}", 1);
        }

        // Each one gets the name of the next, which is the longest way that there is.
        var looks = 0;
        bench.Disk.OnStep = (step, _) => looks += step == "Look" ? 1 : 0;
        var run = bench.Do(new FileRenames([.. Enumerable.Range(0, 10_000).Select(i => (bench.Get($"{i:00000}"), $"{i + 1:00000}"))]).Run);
        Assert.HasCount(10_000, run.Steps);
        Assert.IsLessThan(60_000, looks);
    }

    [TestMethod]
    public void TheRule_KeepsEndings_AndTellsWhatIsNotPossible()
    {
        FileEntry[] files = [Create("Trip 2.jpg"), Create("Trip 10.jpg"), Create(".notes"), Create("Old.stuff", FileKind.Folder)];
        var others = new TakenNames(new[] { "Trip 2.jpg", "Trip 10.jpg", ".notes", "Old.stuff", "sea 3" }.Select(static name => FileNames.GetLike(Path.Join("/x", name))).ToHashSet(), new HashSet<string>());
        Assert.AreEqual("Sea 1.jpg|Sea 2.jpg|Sea 3! This name is taken.|Sea 4", Apply(new NameRule { Name = " Sea " }));
        Assert.AreEqual("08.jpg|09.jpg|10|11", Apply(new NameRule { Start = 8 }));
        Assert.AreEqual("Trip-2.jpg|Trip-10.jpg|.notes|Old.stuff", Apply(new NameRule { Change = NameChange.Replace, Find = " ", With = "-" }));
        Assert.AreEqual("Trip 2.jpg|Trip 2.jpg! Another one gets this name too.|.notes|Old.stuff", Apply(new NameRule { Change = NameChange.Replace, Find = "10", With = "2" }));
        Assert.AreEqual(".jpg! Nothing is left of the name.|Trip 10.jpg|.notes|Old.stuff", Apply(new NameRule { Change = NameChange.Replace, Find = "Trip 2" }));
        Assert.AreEqual("Trip 2.jpg|Trip 10.jpg|.notes|Old.stuff", Apply(new NameRule { Change = NameChange.Replace }));
        Assert.AreEqual("a/Trip 2 b.jpg! A name has no / in it.|a/Trip 10 b.jpg! A name has no / in it.|a/.notes b! A name has no / in it.|a/Old.stuff b! A name has no / in it.", Apply(new NameRule { Change = NameChange.Add, Before = "a/", After = " b" }));
        Assert.AreEqual("Trip", NameRule.FindName(files[..2], "Folder"));
        Assert.AreEqual("Folder", NameRule.FindName(files, "Folder"));

        string Apply(NameRule rule) => string.Join('|', rule.Apply(files, others).Select(static name => name.Name + (name.Problem is { } problem ? $"! {problem}" : "")));

        static FileEntry Create(string name, FileKind kind = FileKind.File) => new(FileEntry.GetNextId(), "/x", name, kind, 1, default, default);
    }

    [TestMethod]
    [DataRow(FilesView.List)]
    [DataRow(FilesView.Tiles)]
    public void SeveralFiles_GetTheirNamesInADialog(FilesView view)
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.Show(view);
        bench.List.Focus();
        bench.App.Turn();
        bench.App.PressKey(Key.A, KeyModifiers.Control);
        bench.App.PressKey(Key.F2);
        bench.App.FinishMotion();
        Assert.AreEqual("Rename 3 items", bench.App.Find(Role.Dialog).Name);

        // The name is selected, so the user only writes.
        bench.App.Type("Post");
        CollectionAssert.AreEqual((string[])["Post 1.pdf", "Post 2.txt", "Post 3.txt"], GetNewNames(bench));
        bench.App.PressKey(Key.Escape);
        CollectionAssert.AreEqual((string[])["Contract.pdf", "Garden.txt", "To the school.txt"], bench.Names);

        bench.App.PressKey(Key.F2);
        bench.App.FinishMotion();
        bench.App.Find(Role.RadioButton, "Replace a text").Click();
        Assert.IsFalse(bench.App.Find(Role.Dialog).Find(Role.Button, "Rename").IsEnabled, "No name changes.");
        bench.App.Find(Role.TextBox, "Find").Fill("Garden");
        bench.App.Find(Role.TextBox, "Replace with").Fill("Contract");
        CollectionAssert.AreEqual((string[])["Contract.pdf", "Contract.txt", "To the school.txt"], GetNewNames(bench));
        bench.App.PressKey(Key.Enter);
        bench.PassUntil(() => bench.Names is ["Contract.pdf", "Contract.txt", "To the school.txt"]);

        // The name is there at once. The rest follows when the disk has it too.
        bench.PassUntil(() => bench.Files.Changes.UndoName == "Rename 1 item" && bench.View.GetSelected().Count == 3, "Not all files are selected.");
        bench.Undo();
        bench.PassUntil(() => bench.Names is ["Contract.pdf", "Garden.txt", "To the school.txt"]);
    }

    [TestMethod]
    [DataRow(1100, false)]
    [DataRow(420, true)]
    public void TheDialog_LooksRight(int width, bool isLight)
    {
        using var bench = new FilesBench(new SizeF64(width, 700), isLight ? Theme.Aubade : null);
        bench.Open("Letters");
        bench.List.Focus();
        bench.App.Turn();
        bench.App.PressKey(Key.A, KeyModifiers.Control);
        bench.App.PressKey(Key.F2);
        bench.App.FinishMotion();
        if (isLight)
        {
            bench.App.Find(Role.RadioButton, "Replace a text").Click();
            bench.App.Find(Role.TextBox, "Find").Fill("Garden");
            bench.App.FinishMotion();
        }

        bench.App.Verify($"{width}");
    }

    private static string[] GetNewNames(FilesBench bench) => [.. bench.App.Find(Role.List, "New names").FindAll(Role.ListItem).Select(static row => row.Name!.Split(" was ")[0].Split(" stays")[0])];

    private static (string Path, string Name)[] Parse(WorkBench bench, string names) => [.. names.Split(' ').Select(static name => name.Split('>')).Select(parts => (bench.Get(parts[0]), parts[1][(parts[1].StartsWith("loose/", StringComparison.Ordinal) ? 6 : 0)..]))];
}
