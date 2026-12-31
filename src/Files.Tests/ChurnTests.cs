// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using Files.Model;
using Files.Sources;
using XenoAtom.UI.Controls;

namespace Files.Tests;

/// <summary>Another program changes files at random, and in each pause the app shows what a fresh look at the disk finds: the names, the selection and the open folders of the tree.</summary>
[TestClass]
[DoNotParallelize] // It counts what the whole process keeps.
public sealed class ChurnTests
{
    /// <summary>For a long run: how many seconds it takes, and the seed, such as <c>3600,7</c>. In it, each pause must be over in 2 seconds.</summary>
    private const string LongRun = "FILES_CHURN";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(1, false)]
    [DataRow(2, false)]
    [DataRow(3, true)]
    [DataRow(4, true)]
    public void RandomChanges_AreThereAfterEachBurst_AlsoWhenNobodyTellsOfThem(int seed, bool isLossy)
    {
        var random = new Random(seed);
        using var bench = new FilesBench(create: static time =>
        {
            var disk = new PracticeFiles(time);
            disk.AddFolder("Work");
            return disk;
        });
        var disk = new PlayedDisk(bench.Disk);
        var churn = new Churn(random, disk);
        churn.Fill();
        churn.Begin(bench);
        for (var burst = 0; burst < 60; burst++)
        {
            churn.Look();
            if (isLossy)
            {
                bench.Disk.LosesHints = random.Next(3) > 0;
            }

            for (var i = random.Next(1, 60); i > 0; i--)
            {
                churn.Change();
                if (random.Next(8) == 0)
                {
                    bench.Pass(.1);
                }
            }

            if (isLossy && random.Next(3) == 0)
            {
                bench.Disk.Overflow(isLost: random.Next(2) == 0);
            }

            var pause = Stopwatch.GetTimestamp();
            while (churn.FindDifference() is { } difference)
            {
                Assert.IsLessThan(10, Stopwatch.GetElapsedTime(pause).TotalSeconds, $"Seed {seed}, burst {burst}: {difference}\n{bench.App.GetTree()}");
                bench.Pass(.1);
                Thread.Sleep(1);
            }
        }
    }

    /// <summary>The same with a real folder, the real notifications of the system and the real time: 100 changes in each second, with a pause after some of them.</summary>
    [TestMethod]
    public void AHundredChangesInEachSecond_AreThereInEachPause()
    {
        var (seconds, seed, isLong) = Environment.GetEnvironmentVariable(LongRun)?.Split(',') is [var length, var number]
            ? (double.Parse(length, CultureInfo.InvariantCulture), int.Parse(number, CultureInfo.InvariantCulture), true)
            : (4, 7, false);
        using var temp = new TempFolder();
        Directory.CreateDirectory(temp.Get("Work"));
        using var bench = new FilesBench(create: _ => new ComputerFiles(null, temp.Path));
        var churn = new Churn(new Random(seed), new RealDisk(temp));
        churn.Fill();
        churn.Begin(bench);
        var (begin, last, told) = (Stopwatch.GetTimestamp(), Stopwatch.GetTimestamp(), Stopwatch.GetTimestamp());
        var (changes, pauses, slowest, sum) = (0L, 0, TimeSpan.Zero, TimeSpan.Zero);
        while (Stopwatch.GetElapsedTime(begin).TotalSeconds < seconds)
        {
            churn.Look();
            var (burst, count, done) = (Stopwatch.GetTimestamp(), 0, isLong ? 5 + (pauses % 4 * 5) : 1);
            while (Stopwatch.GetElapsedTime(burst) is var time && time.TotalSeconds < done)
            {
                for (; count < time.TotalSeconds * 100; count++)
                {
                    churn.Change();
                }

                Go();
            }

            changes += count;
            var pause = Stopwatch.GetTimestamp();
            string? difference = null;
            while ((difference = churn.FindDifference()) is not null)
            {
                Assert.IsLessThan(isLong ? 2 : 20, Stopwatch.GetElapsedTime(pause).TotalSeconds, $"Pause {pauses} after {Stopwatch.GetElapsedTime(begin)}: {difference}");
                Go();
            }

            var needed = Stopwatch.GetElapsedTime(pause);
            (slowest, sum) = (needed > slowest ? needed : slowest, sum + needed);
            pauses++;
            if (isLong && (pauses == 10 || Stopwatch.GetElapsedTime(told).TotalMinutes >= 5))
            {
                told = Stopwatch.GetTimestamp();
                Tell();
            }
        }

        Tell();

        void Go()
        {
            // The clock of the app goes as fast as the real one.
            var now = Stopwatch.GetTimestamp();
            bench.App.Advance(Stopwatch.GetElapsedTime(last, now));
            last = now;
            Thread.Sleep(5);
        }

        void Tell() => TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{Stopwatch.GetElapsedTime(begin):hh\\:mm\\:ss}: {changes} changes, {pauses} pauses, right after {sum.TotalMilliseconds / pauses:0} ms on average and {slowest.TotalMilliseconds:0} ms at most, {GC.GetTotalMemory(forceFullCollection: true) / 1024 / 1024} MB"));
    }

    /// <summary>The disk as another program changes it. The paths are those in the disk.</summary>
    private interface IChangedDisk
    {
        void CreateFolder(string path);

        void Write(string path, string text);

        void Move(string from, string to);

        void Remove(string path);
    }

    private sealed class PlayedDisk(PracticeFiles disk) : IChangedDisk
    {
        public void CreateFolder(string path) => disk.AddFolder(path);

        public void Write(string path, string text) => disk.Write(path, text);

        public void Move(string from, string to) => disk.Move(from, to);

        public void Remove(string path) => disk.Remove(path);
    }

    private sealed class RealDisk(TempFolder temp) : IChangedDisk
    {
        public void CreateFolder(string path) => Directory.CreateDirectory(Get(path));

        public void Write(string path, string text) => File.WriteAllText(Get(path), text);

        public void Move(string from, string to) => Directory.Move(Get(from), Get(to));

        public void Remove(string path)
        {
            var full = Get(path);
            if (File.Exists(full))
            {
                File.Delete(full);
            }
            else
            {
                Directory.Delete(full, recursive: true);
            }
        }

        // Nothing outside of the folder of the test is ever touched, and there are no links in it.
        private string Get(string path)
        {
            var full = Path.GetFullPath(temp.Get(path));
            Assert.StartsWith(temp.Path + Path.DirectorySeparatorChar + "Work", full);
            return full;
        }
    }

    /// <summary>Changes files at random, and remembers what the app has to keep.</summary>
    private sealed class Churn(Random random, IChangedDisk disk)
    {
        private const string Open = "Work";

        // The names of all that is there, by the folder.
        private readonly SortedDictionary<string, SortedSet<string>> _folders = new(StringComparer.Ordinal) { [Open] = new(StringComparer.Ordinal) };
        private readonly SortedDictionary<string, SortedSet<string>> _files = new(StringComparer.Ordinal) { [Open] = new(StringComparer.Ordinal) };

        // The names in the open folder that were selected at the last look, and those that have changed since then.
        private readonly HashSet<string> _selected = [];
        private readonly HashSet<string> _touched = [];

        // Where the folders are now that were open in the tree.
        private readonly HashSet<string> _expanded = [];
        private FilesBench _bench = null!;
        private TreeView<Folder, long> _tree = null!;
        private int _count;

        public void Fill()
        {
            for (var i = 0; i < 300; i++)
            {
                Change();
            }
        }

        public void Begin(FilesBench bench)
        {
            _bench = bench;
            bench.ShowTree();
            bench.Open(Open);
            _tree = bench.App.Find<TreeView<Folder, long>>().Visual;
        }

        /// <summary>Selects some files, opens and closes some folders of the tree, and remembers it.</summary>
        public void Look()
        {
            _bench.App.Run(() =>
            {
                _bench.View.Selection.Clear();
                _bench.View.Selection.Add([.. _bench.View.Items.Where(_ => random.Next(3) == 0).Select(static entry => entry.Id)]);
                foreach (var folder in GetFolders(isAll: true))
                {
                    if (folder.Name == Open || random.Next(3) > 0)
                    {
                        _tree.Expanded.Add(folder.Id);
                    }
                    else
                    {
                        _tree.Expanded.Remove(folder.Id);
                    }
                }
            });
            _bench.Pass(.1);
            _selected.Clear();
            _selected.UnionWith(_bench.View.GetSelected().Select(static entry => entry.Name));
            _touched.Clear();
            _expanded.Clear();
            _expanded.UnionWith(GetFolders(isAll: false).Select(GetPath));
        }

        /// <summary>Changes one thing.</summary>
        public void Change()
        {
            // Most of it in the open folder.
            var folder = random.Next(2) == 0 ? Open : Pick(_folders.Keys);
            var (files, folders) = (_files[folder], _folders[folder]);
            switch (random.Next(12))
            {
                case <= 2 when files.Count > 0:
                    Remove(folder, Pick(files));
                    break;
                case <= 4 when files.Count > 0:
                    Move(folder, Pick(files), random.Next(3) == 0 ? Pick(_folders.Keys) : folder, isFolder: false);
                    break;
                case 5 when files.Count > 0:
                    disk.Write(Join(folder, Pick(files)), new string('x', random.Next(1, 2000)));
                    break;
                case 6 when folders.Count > 0:
                    // Also with what is in it.
                    Remove(folder, Pick(folders));
                    break;
                case 7 or 8 when folders.Count > 0:
                    var name = Pick(folders);
                    var target = random.Next(3) == 0 ? Pick(_folders.Keys) : folder;
                    Move(folder, name, IsIn(target, Join(folder, name)) ? folder : target, isFolder: true);
                    break;
                case 9 when folder.Count(static letter => letter == '/') < 3 && folders.Count < 8:
                    name = GetName();
                    disk.CreateFolder(Join(folder, name));
                    folders.Add(name);
                    _folders[Join(folder, name)] = new(StringComparer.Ordinal);
                    _files[Join(folder, name)] = new(StringComparer.Ordinal);
                    Touch(folder, name);
                    break;
                default:
                    if (files.Count < 300)
                    {
                        name = $"{GetName()}.txt";
                        disk.Write(Join(folder, name), "x");
                        files.Add(name);
                        Touch(folder, name);
                    }

                    break;
            }
        }

        /// <summary>Compares the app with the disk.</summary>
        /// <returns>What is different, or <see langword="null"/>.</returns>
        public string? FindDifference()
        {
            string? result = null;
            _bench.App.Run(() => result = Find());
            return result;
        }

        private string? Find()
        {
            if (_bench.Pane.Current is not { Name: Open })
            {
                return "Another folder is open.";
            }

            var path = _bench.Path(Open);
            var fresh = _bench.Source.Read(path, new EntryTable(path)).ToDictionary(static entry => entry.Name);

            // The test itself is right about the disk.
            Assert.IsTrue(fresh.Keys.ToHashSet().SetEquals(_files[Open].Concat(_folders[Open])));
            var items = _bench.View.Items;
            if (items.Count != fresh.Count)
            {
                return $"{items.Count} files are shown, and {fresh.Count} are there.";
            }

            for (var i = 0; i < items.Count; i++)
            {
                if (!fresh.TryGetValue(items[i].Name, out var entry) || (entry.Size, entry.Kind, entry.Modified) != (items[i].Size, items[i].Kind, items[i].Modified))
                {
                    return $"{items[i].Name} is shown with {items[i].Size} bytes, and there is {entry}.";
                }

                if (i > 0 && !IsInOrder(items[i - 1], items[i]))
                {
                    return $"{items[i - 1].Name} is before {items[i].Name}.";
                }
            }

            var selected = _bench.View.GetSelected().Select(static entry => entry.Name).ToHashSet();
            if (_selected.Except(_touched).FirstOrDefault(name => !selected.Contains(name)) is { } lost)
            {
                return $"{lost} is not selected any more.";
            }

            if (selected.Except(_selected).FirstOrDefault() is { } wrong)
            {
                return $"{wrong} is selected, and nobody has selected it.";
            }

            var open = GetFolders(isAll: false).ToDictionary(GetPath);
            if (_expanded.FirstOrDefault(folder => !open.ContainsKey(folder)) is { } closed)
            {
                return $"{closed} is closed in the tree.";
            }

            foreach (var (name, folder) in open)
            {
                if (!_folders.TryGetValue(name, out var folders))
                {
                    return $"{name} is in the tree, and has gone.";
                }

                var shown = folder.Children.Items.Select(static child => child.Name).ToArray();
                if (!folders.SetEquals(shown) || shown.Length != folders.Count)
                {
                    return $"{name} has {string.Join(' ', shown)} in the tree, and there are {string.Join(' ', folders)}.";
                }
            }

            return null;
        }

        // Folders first, and then as the language of the user sorts names. The numbers in these names have the same length, and there are no large letters.
        private static bool IsInOrder(FileEntry first, FileEntry second) => first.IsFolder != second.IsFolder ? first.IsFolder : string.CompareOrdinal(first.Name, second.Name) < 0;

        /// <summary>Gets the folders that the tree shows open, or all that it shows.</summary>
        private List<Folder> GetFolders(bool isAll)
        {
            var found = new List<Folder>();
            Add(_bench.Session.Places[0].Children.Items);
            return found;

            void Add(IEnumerable<Folder> folders)
            {
                foreach (var folder in folders)
                {
                    var isOpen = _tree.Expanded.Contains(folder.Id);
                    if (isOpen || isAll)
                    {
                        found.Add(folder);
                    }

                    if (isOpen)
                    {
                        Add(folder.Children.Items);
                    }
                }
            }
        }

        private string GetPath(Folder folder) => folder.Path[(_bench.Session.Places[0].Path.TrimEnd(Path.DirectorySeparatorChar).Length + 1)..].Replace(Path.DirectorySeparatorChar, '/');

        private void Remove(string folder, string name)
        {
            var path = Join(folder, name);
            disk.Remove(path);
            Touch(folder, name);
            _files[folder].Remove(name);
            if (_folders[folder].Remove(name))
            {
                foreach (var gone in _folders.Keys.Where(other => IsIn(other, path)).ToArray())
                {
                    _folders.Remove(gone);
                    _files.Remove(gone);
                }

                _expanded.RemoveWhere(other => IsIn(other, path));
            }
        }

        private void Move(string folder, string name, string target, bool isFolder)
        {
            var next = isFolder ? GetName() : $"{GetName()}.txt";
            var (from, to) = (Join(folder, name), Join(target, next));
            disk.Move(from, to);
            Touch(folder, name);
            Touch(target, next);
            var names = isFolder ? _folders : _files;
            names[folder].Remove(name);
            names[target].Add(next);
            if (isFolder)
            {
                foreach (var old in _folders.Keys.Where(other => IsIn(other, from)).ToArray())
                {
                    (_folders[to + old[from.Length..]], _files[to + old[from.Length..]]) = (_folders[old], _files[old]);
                    _folders.Remove(old);
                    _files.Remove(old);
                }

                // With another name in its folder it stays open. In another folder it is a new one for the app.
                var open = _expanded.Where(other => IsIn(other, from)).ToArray();
                _expanded.ExceptWith(open);
                if (folder == target)
                {
                    _expanded.UnionWith(open.Select(old => to + old[from.Length..]));
                }
            }
        }

        private void Touch(string folder, string name)
        {
            if (folder == Open)
            {
                _touched.Add(name);
            }
        }

        private string GetName() => string.Create(CultureInfo.InvariantCulture, $"{(char)('a' + random.Next(26))}{_count++:0000000}");

        private string Pick(IReadOnlyCollection<string> names) => names.ElementAt(random.Next(names.Count));

        private static string Join(string folder, string name) => $"{folder}/{name}";

        private static bool IsIn(string path, string folder) => path == folder || path.StartsWith(folder + "/", StringComparison.Ordinal);
    }
}
