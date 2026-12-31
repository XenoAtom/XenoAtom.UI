// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;
using Settings.Sources;

namespace Settings.Tests;

/// <summary>Settings in a file: nobody reads half of one, and nothing in it gets lost.</summary>
[TestClass]
public sealed class FileTests
{
    private readonly string _folder = Directory.CreateTempSubdirectory("settings-tests-").FullName;

    private string File1 => Path.Combine(_folder, "app", "look.json");

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public async Task Save_WritesOnlyWhatIsSet()
    {
        var source = Create();
        var state = source.Read("look");
        Assert.AreEqual("none", state.View);
        Assert.AreEqual("\"System\"", Get(state, "theme").Value);
        Assert.AreEqual(SettingOrigin.Default, Get(state, "theme").Origin);
        await SaveAsync(source, state.View, new SettingEdit("theme", SettingEditKind.Set, "\"Aubade\""), new SettingEdit("textSize", SettingEditKind.Set, "120"));
        Assert.AreEqual("""{"textSize":120,"theme":"Aubade"}""", Squeeze());

        // Another program can read it at any time, so there is never a part of it. Beside it stays only what lets two programs save one after the other.
        CollectionAssert.AreEquivalent(new[] { File1, $"{File1}.lock" }, Directory.GetFiles(Path.GetDirectoryName(File1)!));
        state = source.Read("look");
        Assert.AreEqual(SettingOrigin.Here, Get(state, "theme").Origin);
        await SaveAsync(source, state.View, new SettingEdit("theme", SettingEditKind.Reset));
        Assert.AreEqual("""{"textSize":120}""", Squeeze());
    }

    [TestMethod]
    public async Task ChangedFile_IsAConflict()
    {
        var source = Create();
        var view = source.Read("look").View;
        Write("""{"theme":"Marcato"}""");
        var exception = await Assert.ThrowsExactlyAsync<SettingsException>(() => SaveAsync(source, view, new SettingEdit("theme", SettingEditKind.Set, "\"Aubade\"")));
        Assert.AreEqual(SettingsFailure.Conflict, exception.Failure);
        Assert.AreEqual("""{"theme":"Marcato"}""", Squeeze());
    }

    [TestMethod]
    public async Task WrongAndUnknownValues_DoNotCountAndStay()
    {
        // By hand, with a comment and a comma too much.
        Write("""
            {
              // Mine
              "theme": "Pink",
              "textSize": "large",
              "density": "Touch",
              "later": { "a": [1, 2] },
            }
            """);
        var source = Create();
        var state = source.Read("look");
        Assert.AreEqual("\"System\"", Get(state, "theme").Value);
        Assert.AreEqual("100", Get(state, "textSize").Value);
        Assert.AreEqual("\"Touch\"", Get(state, "density").Value);
        CollectionAssert.AreEquivalent(new[] { "theme", "textSize" }, state.Problems.Select(static problem => problem.Path).ToArray());
        StringAssert.Contains(state.Problems[0].Text, File1);
        await SaveAsync(source, state.View, new SettingEdit("theme", SettingEditKind.Set, "\"Nocturne\""));
        Assert.AreEqual("""{"density":"Touch","later":{"a":[1,2]},"textSize":"large","theme":"Nocturne"}""", Squeeze());
    }

    [TestMethod]
    [DataRow("{ \"theme\": ")]
    [DataRow("[1]")]
    [DataRow("")]
    public async Task FileThatIsNoJson_IsKeptBesideTheNewOne(string text)
    {
        Write(text);
        var source = Create();
        var state = source.Read("look");
        Assert.IsNotNull(state.Notice);
        Assert.IsTrue(state.Values.All(static value => value.Origin == SettingOrigin.Default));
        await SaveAsync(source, state.View, new SettingEdit("theme", SettingEditKind.Set, "\"Aubade\""));
        Assert.AreEqual("""{"theme":"Aubade"}""", Squeeze());
        Assert.AreEqual(text, File.ReadAllText($"{File1}.broken"));
        Assert.IsNull(source.Read("look").Notice);
    }

    [TestMethod]
    public async Task Watch_TellsOfOtherPrograms()
    {
        Action tell = static () => { };
        var isListening = false;
        var source = new FileSettings(new SettingsFile(Schemas.Read("look"), File1))
        {
            Listen = (_, action) =>
            {
                (tell, isListening) = (action, true);
                return new MemoryStream();
            },
        };
        await using var states = source.WatchAsync("look").GetAsyncEnumerator();
        Assert.IsTrue(await states.MoveNextAsync());
        Assert.AreEqual("none", states.Current.View);
        Assert.IsTrue(isListening);

        // The news can come before anybody waits for it, more than once, and also when nothing is new.
        Write("""{"theme":"Marcato"}""");
        tell();
        tell();
        Assert.IsTrue(await states.MoveNextAsync());
        Assert.AreEqual("\"Marcato\"", Get(states.Current, "theme").Value);
        var next = states.MoveNextAsync();
        tell();
        File.Delete(File1);
        tell();
        Assert.IsTrue(await next);
        Assert.AreEqual("none", states.Current.View);
    }

    [TestMethod]
    public async Task Watch_HearsTheSystem()
    {
        await using var states = Create().WatchAsync("look").GetAsyncEnumerator();
        Assert.IsTrue(await states.MoveNextAsync());
        var next = states.MoveNextAsync().AsTask();

        // The system can tell late, and can lose the news of a change. So there is one more until it has told of any.
        for (var i = 0; !next.IsCompleted; i++)
        {
            Assert.IsLessThan(600, i, "The system has told of none of the changes.");
            Write($$"""{"textSize":{{100 + (i % 2)}}}""");
            await Task.WhenAny(next, Task.Delay(200));
        }

        Assert.IsTrue(await next);
        Assert.AreNotEqual("none", states.Current.View);
    }

    [TestMethod]
    public async Task TwoPrograms_LoseNothing()
    {
        // Each counts up what the other has written, so a change that gets lost is missing at the end.
        const string Schema = """{ "title": "look", "type": "object", "properties": { "count": { "type": "integer", "default": 0 } }, "x-risk": "None" }""";
        const int Count = 40;
        await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Task.Run(async () =>
        {
            var source = new FileSettings(new SettingsFile(Schema, File1));
            for (var saved = 0; saved < Count;)
            {
                var state = source.Read("look");
                var next = SettingJson.ReadNumber(Get(state, "count").Value) + 1;
                try
                {
                    await SaveAsync(source, state.View, new SettingEdit("count", SettingEditKind.Set, SettingJson.Write(next)));
                    saved++;
                }
                catch (SettingsException exception) when (exception.Failure == SettingsFailure.Conflict)
                {
                }
            }
        })));
        Assert.AreEqual($$"""{"count":{{3 * Count}}}""", Squeeze());
    }

    [TestMethod]
    public async Task OwnSave_IsToldWithoutTheSystem()
    {
        var source = Create();
        using var end = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await using var states = source.WatchAsync("look", end.Token).GetAsyncEnumerator(end.Token);
        Assert.IsTrue(await states.MoveNextAsync());

        // A folder that goes and comes again is another one for the watcher of the system.
        Directory.Delete(Path.GetDirectoryName(File1)!, recursive: true);
        await SaveAsync(source, "none", new SettingEdit("theme", SettingEditKind.Set, "\"Aubade\""));
        Assert.IsTrue(await states.MoveNextAsync());
        Assert.AreEqual("\"Aubade\"", Get(states.Current, "theme").Value);
    }

    [TestMethod]
    public void NumberThatIsTooLarge_IsOnlyAProblem()
    {
        Write("""{"textSize":1e999}""");
        var state = Create().Read("look");
        Assert.AreEqual("100", Get(state, "textSize").Value);
        Assert.AreEqual("textSize", state.Problems.Single().Path);
    }

    [TestMethod]
    public async Task FolderThatCannotBeWritten_SaysWhy()
    {
        // A file is where the folder would be.
        File.WriteAllText(Path.Combine(_folder, "app"), "");
        var source = Create();
        var exception = await Assert.ThrowsExactlyAsync<SettingsException>(() => SaveAsync(source, source.Read("look").View, new SettingEdit("theme", SettingEditKind.Set, "\"Aubade\"")));
        Assert.AreEqual(SettingsFailure.Failed, exception.Failure);
        Assert.AreNotEqual("", exception.Message);
    }

    private static SettingValue Get(SettingsState state, string path) => state.Values.First(value => value.Path == path);

    private static async Task SaveAsync(FileSettings source, string view, params SettingEdit[] edits)
    {
        var last = SaveStage.Working;
        await foreach (var step in source.SaveAsync(new SaveRequest("1", "look", view, edits, [])))
        {
            last = step.Stage;
        }

        Assert.AreEqual(SaveStage.Saved, last);
    }

    private FileSettings Create() => new(new SettingsFile(Schemas.Read("look"), File1));

    private void Write(string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File1)!);
        File.WriteAllText(File1, text);
    }

    private string Squeeze() => string.Concat(File.ReadAllText(File1).Where(static character => !char.IsWhiteSpace(character)));
}
