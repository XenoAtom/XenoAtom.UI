// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Editor.Model;
using Editor.Sources;

namespace Editor.Tests;

/// <summary>Whatever somebody does, and another program at the same time: the app has the texts that a simple model has, and so has the disk.</summary>
[TestClass]
public class RandomTests
{
    private static readonly string s_root = Path.Join(PracticeDisk.Root, "work");
    private static readonly string[] s_names = ["a.txt", "b.txt", "c.txt", "d.txt", "e.txt"];

    // EDITOR_RANDOM=2000,7 does 2000 steps with the seed 7 only.
    public static IEnumerable<object[]> Runs
        => Environment.GetEnvironmentVariable("EDITOR_RANDOM")?.Split(',') is [var steps, var seed]
            ? [[int.Parse(seed, CultureInfo.InvariantCulture), int.Parse(steps, CultureInfo.InvariantCulture)]]
            : [[1, 150], [2, 150], [3, 150], [4, 150]];

    [TestMethod]
    [DynamicData(nameof(Runs))]
    public void TheApp_DoesWhatTheModelDoes(int seed, int steps)
    {
        var random = new Random(seed);
        var disk = new PracticeDisk(TimeProvider.System);
        var files = new Dictionary<string, FileModel>();
        var texts = new Dictionary<string, TextModel>();
        foreach (var name in s_names[..3])
        {
            Write(name, $"first of {name}\n");
        }

        using var bench = new EditorBench(disk: disk, folder: s_root);

        // Somebody who watches the app, such as an agent, reads it in the middle of a change.
        using var listening = seed % 2 == 0 ? bench.App.Inspector.Changes.Listen() : null;
        var log = new List<string>();
        for (var i = 0; i < steps; i++)
        {
            var name = s_names[random.Next(s_names.Length)];
            var text = texts.GetValueOrDefault(name);
            var open = text is null ? null : bench.Get(() => bench.Session.Find(Get(name)));
            var word = $"{i} ";
            switch (random.Next(13))
            {
                case 0 or 1 when text is null && files.ContainsKey(name):
                    Log("open");
                    bench.Open(name);
                    texts[name] = new TextModel(files[name]);
                    break;
                case 2 or 3 or 4 when text is not null:
                    var place = random.Next(text.Now.Text.Length + 1);
                    Log($"write at {place}");
                    bench.App.Run(() => open!.Document.Insert(place, word));
                    text.Change(text.Now.Text.Insert(place, word));
                    break;
                case 5 when text is not null:
                    Log("save");
                    Save(open!, text, bench.Wait(() => open!.SaveAsync()));
                    break;
                case 6:
                    Log("another program writes");
                    Write(name, random.Next(4) == 0 && files.TryGetValue(name, out var same) ? same.Text : $"theirs {word}\n{files.GetValueOrDefault(name)?.Text}");

                    // Sometimes somebody saves before the app has seen it.
                    if (text is not null && random.Next(3) == 0)
                    {
                        Log("save at once");
                        Save(open!, text, bench.Wait(() => open!.SaveAsync()));
                    }

                    break;
                case 7 when files.ContainsKey(name) && random.Next(2) == 0:
                    Log("another program deletes");
                    disk.Delete(Get(name));
                    files.Remove(name);
                    break;
                case 8 when files.ContainsKey(name):
                    var to = s_names[random.Next(s_names.Length)];
                    if (files.ContainsKey(to) || texts.ContainsKey(to))
                    {
                        continue;
                    }

                    Log($"rename to {to}");
                    Assert.IsTrue(bench.Wait(() => bench.Session.RenameAsync(Get(name), to)), Describe());
                    files.Remove(name, out var moved);
                    files[to] = moved!;
                    if (text is not null)
                    {
                        texts.Remove(name);
                        texts[to] = text;
                    }

                    break;
                case 9 when text is not null:
                    Log("undo");
                    Assert.AreEqual(text.Undo(), bench.Get(open!.Document.Undo), Describe());
                    break;
                case 10 when text is not null:
                    Log("redo");
                    Assert.AreEqual(text.Redo(), bench.Get(open!.Document.Redo), Describe());
                    break;
                case 11 when text is not null && bench.Get(() => open!.Outside) == OutsideChange.Changed:
                    if (random.Next(2) == 0)
                    {
                        Log("take theirs");
                        bench.Wait(open!.ReloadAsync);
                        text.Read(files[name]);
                    }
                    else
                    {
                        Log("keep mine");
                        Assert.IsTrue(bench.Wait(() => open!.SaveAsync(replacesChanges: true)), Describe());
                        Saved(name, text);
                    }

                    break;
                case 12 when text is not null && random.Next(2) == 0:
                    Log("close");
                    bench.App.Run(() => bench.Editor.Active.Remove(bench.Editor.Active.Files.First(file => file.View.Text == open)));
                    texts.Remove(name);
                    break;
                default:
                    continue;
            }

            Compare();

            void Log(string what) => log.Add($"{i}: {name}: {what}");

            void Save(OpenText open, TextModel text, bool isSaved)
            {
                // Without the file, or with the one that the text knows, it is written. Otherwise the user is asked first.
                var file = files.GetValueOrDefault(name);
                if (file is not null && isSaved && text.Now == text.Saved)
                {
                    // A text without changes can have taken the new file before the save.
                    text.Read(file);
                }

                Assert.AreEqual(file is null || file == text.File, isSaved, Describe());
                if (isSaved)
                {
                    Saved(name, text);
                }
            }
        }

        void Saved(string name, TextModel text)
        {
            files[name] = text.File = new FileModel(text.Now.Text);
            text.Saved = text.Now;
        }

        void Write(string name, string text)
        {
            disk.Write(Get(name), text);
            files[name] = new FileModel(text);
        }

        void Compare()
        {
            foreach (var (name, text) in texts)
            {
                // Without changes of the user, what is on the disk is what the app has.
                if (text.Now == text.Saved && files.TryGetValue(name, out var file) && file != text.File)
                {
                    text.Read(file);
                }
            }

            bench.App.Run(bench.Session.CheckTexts);
            bench.App.Advance(TimeSpan.FromMilliseconds(200));
            bench.App.WaitUntil(() => bench.Get(AreSame), Describe());
            foreach (var name in s_names)
            {
                Assert.AreEqual(files.GetValueOrDefault(name)?.Text, disk.TryRead(Get(name)), $"{name} on the disk\n{Describe()}");
            }

            bool AreSame()
            {
                bench.Session.CheckTexts();
                return bench.Session.Texts.Count == texts.Count && texts.All(text => bench.Session.Find(Get(text.Key)) is { Document.IsLoading: false } open
                    && open.Document.CurrentSnapshot.ToString() == text.Value.Now.Text
                    && open.Document.IsModified == (text.Value.Now != text.Value.Saved)
                    && open.Outside == (!files.TryGetValue(text.Key, out var file) ? OutsideChange.Gone : file == text.Value.File ? OutsideChange.None : OutsideChange.Changed));
            }
        }

        string Describe() => $"seed {seed}\n{string.Join("\n", log.TakeLast(25))}";
    }

    private static string Get(string name) => Path.Join(s_root, name);

    /// <summary>A file as somebody has written it. Two with the same text are not the same.</summary>
    private sealed class FileModel(string text)
    {
        public string Text => text;
    }

    /// <summary>A text at one moment.</summary>
    private sealed class Moment(string text)
    {
        public string Text => text;
    }

    /// <summary>An open text: all of its moments, and which one is in the file.</summary>
    private sealed class TextModel
    {
        private readonly List<Moment> _moments;
        private int _index;

        public TextModel(FileModel file)
        {
            _moments = [new Moment(file.Text)];
            (Saved, File) = (Now, file);
        }

        public Moment Now => _moments[_index];

        public Moment Saved { get; set; }

        /// <summary>The file that the text knows.</summary>
        public FileModel File { get; set; }

        public void Change(string text)
        {
            _moments.RemoveRange(_index + 1, _moments.Count - _index - 1);
            _moments.Add(new Moment(text));
            _index++;
        }

        public void Read(FileModel file)
        {
            if (file.Text != Now.Text)
            {
                Change(file.Text);
            }

            (Saved, File) = (Now, file);
        }

        public bool Undo() => _index > 0 && _index-- > 0;

        public bool Redo() => _index < _moments.Count - 1 && ++_index > 0;
    }
}
