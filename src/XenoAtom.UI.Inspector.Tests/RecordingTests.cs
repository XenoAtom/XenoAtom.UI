// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.IO.Compression;
using System.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Inspector.Views;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Tests;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>A recording has what somebody needs for a slow frame, and no more. The file can come from anybody.</summary>
[TestClass]
public class RecordingTests
{
    private const string Head = "\"format\":\"xenoatom.ui.recording\",\"version\":1,\"app\":\"A\"";
    private const string Empty = "\"windows\":[],\"frames\":[],\"changes\":[],\"messages\":[],\"nodes\":[]";

    [TestMethod]
    public void WhatIsWritten_IsRead()
    {
        var recording = Frames.CreateRecording();
        var read = RecordingFile.Read(new MemoryStream(RecordingFile.Write(recording)));
        Assert.AreEqual(recording.App, read.App);
        CollectionAssert.AreEqual(recording.Windows.ToArray(), read.Windows.ToArray());
        CollectionAssert.AreEqual(recording.Frames[0].Scenes.ToArray(), read.Frames[0].Scenes.ToArray());
        CollectionAssert.AreEqual(recording.Frames[0].Frames.ToArray(), read.Frames[0].Frames.ToArray());
        CollectionAssert.AreEqual(recording.Frames[0].GpuTimes.ToArray(), read.Frames[0].GpuTimes.ToArray());
        CollectionAssert.AreEqual(recording.Frames[0].ShownTimes.ToArray(), read.Frames[0].ShownTimes.ToArray());
        CollectionAssert.AreEqual(recording.Changes.ToArray(), read.Changes.ToArray());
        CollectionAssert.AreEqual(recording.Nodes.ToArray(), read.Nodes.ToArray());
    }

    [TestMethod]
    [DataRow("{}", "no recording")]
    [DataRow("[]", "no recording")]
    [DataRow("", "damaged")]
    [DataRow("{\"version\":1,\"format\":\"xenoatom.ui.recording\"}", "no recording")]
    [DataRow("{\"format\":\"xenoatom.ui.recording\",\"version\":2,\"other\":[[[[1]]]]}", "newer inspector")]
    [DataRow("{\"format\":\"xenoatom.ui.recording\",\"version\":1}", "damaged")]
    [DataRow("{" + Head + "," + Empty, "damaged")]
    [DataRow("{" + Head + ",\"windows\":null,\"frames\":[],\"changes\":[],\"messages\":[],\"nodes\":[]}", "damaged")]
    [DataRow("{" + Head + ",\"windows\":[null],\"frames\":[],\"changes\":[],\"messages\":[],\"nodes\":[]}", "damaged")]
    [DataRow("{" + Head + ",\"windows\":[{\"window\":\"1\",\"width\":1e999,\"height\":1,\"scale\":1}],\"frames\":[],\"changes\":[],\"messages\":[],\"nodes\":[]}", "damaged")]
    [DataRow("{" + Head + ",\"windows\":[],\"frames\":[],\"changes\":[],\"messages\":[null],\"nodes\":[]}", "damaged")]
    [DataRow("{" + Head + ",\"windows\":[],\"frames\":[{\"window\":\"1\",\"scenes\":[],\"frames\":[{\"frame\":1,\"end\":9000000000000000000}],\"gpuTimes\":[],\"shownTimes\":[]}],\"changes\":[],\"messages\":[],\"nodes\":[]}", "damaged")]
    [DataRow("{" + Head + ",\"windows\":[],\"frames\":[{\"window\":\"1\",\"scenes\":[],\"frames\":[{\"frame\":1},{\"frame\":1}],\"gpuTimes\":[],\"shownTimes\":[]}],\"changes\":[],\"messages\":[],\"nodes\":[]}", "damaged")]
    [DataRow("{" + Head + ",\"windows\":[],\"frames\":[],\"changes\":[{\"number\":2,\"cause\":2,\"kind\":\"Run\",\"subject\":\"\"}],\"messages\":[],\"nodes\":[]}", "damaged")]
    [DataRow("{" + Head + ",\"windows\":[],\"frames\":[],\"changes\":[{\"number\":2,\"kind\":\"Run\",\"subject\":\"\"},{\"number\":2,\"kind\":\"Run\",\"subject\":\"\"}],\"messages\":[],\"nodes\":[]}", "damaged")]
    [DataRow("{" + Head + ",\"windows\":[],\"frames\":[],\"changes\":[],\"messages\":[],\"nodes\":[{\"number\":1,\"parent\":1,\"type\":\"A\",\"role\":\"B\",\"bounds\":{}}]}", "damaged")]
    [DataRow("{" + Head + ",\"windows\":[],\"frames\":[],\"changes\":[],\"messages\":[],\"nodes\":[{\"number\":1,\"type\":\"A\",\"role\":\"B\"}]}", "damaged")]
    [DataRow("{" + Head + ",\"messages\":[\"\\uD800\"]}", "damaged")]
    [DataRow("{" + Head + ",\"windows\":[],\"frames\":[],\"changes\":[{\"number\":2,\"kind\":\"Run\",\"subject\":\"\",\"target\":\"12.\"}],\"messages\":[],\"nodes\":[]}", "damaged")]
    public void AWrongFile_IsRefusedWithASentence(string json, string expected) => Refuses(Pack(json), expected);

    [TestMethod]
    public void WhatIsNew_IsIgnored()
    {
        Assert.AreEqual("A", RecordingFile.Read(new MemoryStream(Pack($"{{{Head},\"mood\":{{\"a\":[1,2]}},{Empty}}}"))).App);
    }

    [TestMethod]
    public void ADamagedFile_IsRefused_WhereverItIsDamaged()
    {
        var file = RecordingFile.Write(Frames.CreateRecording());
        var random = new Random(7);
        for (var i = 0; i < 400; i++)
        {
            var wrong = file.ToArray();
            if (i % 2 == 0)
            {
                wrong = wrong[..random.Next(wrong.Length)];
            }
            else
            {
                wrong[random.Next(wrong.Length)] ^= (byte)(1 << random.Next(8));
            }

            Open(new MemoryStream(wrong));
        }

        // The same for the JSON, where the checksum does not help.
        var json = Encoding.UTF8.GetString(Unpack(file));
        for (var i = 0; i < 2_000; i++)
        {
            var (start, length) = (random.Next(json.Length), random.Next(1, 20));
            var other = random.Next(json.Length - length);
            var wrong = json.Remove(start, Math.Min(length, json.Length - start)).Insert(start, json.Substring(other, length));
            Open(new MemoryStream(Pack(wrong)));
        }

        static void Open(Stream stream)
        {
            try
            {
                RecordingFile.Read(stream);
            }
            catch (InvalidDataException exception)
            {
                Assert.EndsWith(".", exception.Message);
            }
        }
    }

    [TestMethod]
    public void AFileThatBecomesVeryLarge_IsRefusedEarly()
    {
        // A thousand million spaces, packed into a megabyte.
        var file = new MemoryStream();
        using (var packed = new GZipStream(file, CompressionLevel.Fastest, leaveOpen: true))
        {
            packed.Write(Encoding.UTF8.GetBytes($"{{{Head},"));
            var spaces = new byte[1_000_000];
            Array.Fill(spaces, (byte)' ');
            for (var i = 0; i < 300; i++)
            {
                packed.Write(spaces);
            }
        }

        Refuses(file.ToArray(), "larger");
        Refuses(Pack($"{{{Head},\"messages\":[{string.Join(',', Enumerable.Repeat("{}", 900_000))}]}}"), "larger");
        Refuses(Pack($"{{{Head},\"messages\":[{string.Join(',', Enumerable.Repeat("\"\"", 2_000_000))}]}}"), "larger");
        Refuses(Pack($"{{{Head},\"messages\":[{string.Join(',', Enumerable.Repeat("null", 2_000_000))}]}}"), "larger");
        Refuses(Pack($"{{{Head},\"messages\":[\"{new string('a', 9_000)}\"]}}"), "larger");
        Refuses(Pack($"{{{Head},\"messages\":[\"{new string('a', 9_000)}\\uD800\"]}}"), "damaged");
        Refuses(Pack($"{{{Head},\"x\":{new string('[', 40)}{new string(']', 40)},{Empty}}}"), "damaged");
    }

    [TestMethod]
    public void AVeryDeepTree_IsRefused()
    {
        var nodes = Enumerable.Range(1, 600).Select(static i => new RecordedNode(i, i - 1, "A", "B", new Box(0, 0, 1, 1)));
        var recording = Frames.CreateRecording() with { Nodes = [.. nodes] };
        Assert.ThrowsExactly<InvalidDataException>(() => RecordingFile.Write(recording));
    }

    [TestMethod]
    public void ManyWindows_AreRefused()
    {
        var nodes = Enumerable.Range(1, 2_000).Select(static i => new RecordedNode(i, 0, "A", "B", new Box(0, 0, 1, 1)));
        Assert.ThrowsExactly<InvalidDataException>(() => RecordingFile.Write(Frames.CreateRecording() with { Nodes = [.. nodes] }));
    }

    [TestMethod]
    public void AVisualThatHasComeBack_IsStillFound()
    {
        // The app writes 12.1 for a visual that has left its window once.
        var recording = Frames.CreateRecording();
        var changes = recording.Changes.Select(static change => change with { Target = change.Target is "12" ? "12.1" : change.Target, WriterTarget = "9.2" }).ToArray();
        var read = RecordingFile.Read(new MemoryStream(RecordingFile.Write(recording with { Changes = changes })));
        CollectionAssert.AreEqual(changes, read.Changes.ToArray());
        Assert.Contains("[12.1]", FrameCauses.Write(changes[2]));
        Assert.AreEqual("node:12.1", NodeText.Split(FrameCauses.Write(changes[2])).Single(static run => run.Link is not null).Link!.ToString());
    }

    [TestMethod]
    public void ALongMessage_IsSaved()
    {
        var recording = Frames.CreateRecording() with { Messages = [new string('a', 6_100)] };
        Assert.HasCount(1, RecordingFile.Read(new MemoryStream(RecordingFile.Write(recording))).Messages);
    }

    [TestMethod]
    public void TheNameOfAValue_IsShownBeforeItIsSaved()
    {
        // An app gives it while it runs, so it can be the name of a customer.
        var write = new ChangeInfo(6, 0, nameof(ChangeKind.Write), "State<String> \"CustomerXYZ\"", Name: "Value");
        var draft = new RecordingDraft(Frames.CreateRecording() with { Changes = [write] }, HasApp: true);
        Assert.Contains("CustomerXYZ", string.Join('\n', draft.Names));
        Assert.AreEqual("State<String>", draft.Create(RecordingTexts.Values | RecordingTexts.Messages, draft).Changes.Single().Subject);
        Assert.AreEqual(write.Subject, draft.Create(RecordingTexts.Names, draft).Changes.Single().Subject);
    }

    [TestMethod]
    public void TheValues_HaveNoRowsWithoutOne()
    {
        var draft = new RecordingDraft(Frames.CreateRecording(), HasApp: true);
        var line = Assert.ContainsSingle(draft.Values);
        Assert.Contains("4", line);
    }

    [TestMethod]
    public void SavedInOneInspector_OpenInAnother()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.{RecordingFile.Extension}");
        try
        {
            using (var app = new WatchedApp("Shop", Shop.Create))
            using (var bench = new InspectorBench(app))
            {
                bench.App.PressKey(Key.E, KeyModifiers.Control);
                app.Do(static test => test.Find("save").Click());
                bench.WaitUntil(() => bench.Session.Frames is { } frames && frames.Frames.Any(static frame => frame.Work is not null));
                Save(bench, path);
            }

            using var other = new InspectorBench();
            other.App.PressKey(Key.O, KeyModifiers.Control);
            other.App.System.Dialogs.Answer(path);
            other.WaitUntil(() => other.Session is { IsRecorded: true, Tree.Roots.Count: > 0 });
            Assert.IsTrue(other.HasRow("TextBlock #price"));
            other.Row("TextBlock #price").Click();
            other.WaitForDetails();
            other.App.PressKey(Key.L, KeyModifiers.Control);
            other.WaitUntil(() => other.Session.Frames is { Frames.Count: > 0 });
            other.App.Run(() => other.Inspector.TimeLine.Select(other.Session.Frames!.Frames.Last(static frame => frame.Work is not null).Key));
            other.WaitUntil(() => other.Session.Causes is { Changes.Count: > 0 });
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void ByDefault_NoTextOfTheAppIsInTheFile()
    {
        var recording = SaveWith(["Ids of visuals"]);
        Assert.DoesNotContain("save", recording);
        Assert.DoesNotContain("melody", recording);
        Assert.DoesNotContain("KeyDown M", recording);
        Assert.DoesNotContain("Your basket", recording);
        Assert.DoesNotContain("/apps/", recording);
    }

    [TestMethod]
    public void ValuesAreInTheFile_OnlyWhenSomebodyHasSaidSo_AndNeverASecret()
    {
        var recording = SaveWith(["Values and pressed keys"]);
        Assert.Contains("melody", recording);
        Assert.Contains("\"save\"", recording);
        Assert.DoesNotContain("hunter2", recording);
        Assert.DoesNotContain("KeyDown H", recording);
    }

    [TestMethod]
    public void AValueThatHasBecomeASecret_IsLeftOut()
    {
        // The dialog was open when a field for a password began to follow the value, so the app does not tell it any more.
        var draft = new RecordingDraft(Frames.CreateRecording(), HasApp: true);
        var write = draft.Recording.Changes.First(static change => change.NewValue is not null);
        var now = draft with { Recording = draft.Recording with { Changes = [.. draft.Recording.Changes.Select(change => change == write ? change with { OldValue = null, NewValue = null, IsSecret = true } : change)] } };
        var all = RecordingTexts.Names | RecordingTexts.Values | RecordingTexts.Messages;
        Assert.IsNull(draft.Create(all, now).Changes.Single(change => change.Number == write.Number).NewValue);
        Assert.AreEqual(write, draft.Create(all, draft).Changes.Single(change => change.Number == write.Number));

        // Nor does an app that has ended, and one that has forgotten the change.
        Assert.IsTrue(draft.Create(all, draft with { HasApp = false }).Changes.All(static change => change.NewValue is null));
        Assert.IsTrue(draft.Create(all, draft with { Recording = draft.Recording with { Changes = [], Messages = [] } }) is { Messages.Count: 0 } without && without.Changes.All(static change => change.NewValue is null));
    }

    [TestMethod]
    public void AWrongFile_LeavesWhatIsShown()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "Hello");
            bench.App.PressKey(Key.O, KeyModifiers.Control);
            bench.App.System.Dialogs.Answer(path);
            bench.WaitUntil(() => bench.App.Exists(Role.Dialog, $"{Path.GetFileName(path)} cannot be opened."));
            Assert.IsTrue(bench.App.FindAll(Role.Text).Any(static text => text.Name?.Contains("no recording", StringComparison.Ordinal) == true));
            bench.App.FindAll(Role.Button, "Close")[^1].Click();
            Assert.IsFalse(bench.Session.IsRecorded);
            Assert.IsTrue(bench.HasRow("TextBlock #price"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void WhileItRecords_MoreIsKeptThanTheAppHas()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        bench.App.Run(() => bench.Session.IsRecording = true);
        for (var i = 0; i < 40; i++)
        {
            app.Do(static test =>
            {
                for (var j = 0; j < 10; j++)
                {
                    test.Find("save").Click();
                }
            });
            bench.RunFor(TimeSpan.FromMilliseconds(30));
        }

        var draft = Task.FromResult<RecordingDraft?>(null);
        bench.App.Run(() => draft = bench.Session.CreateDraftAsync());
        bench.WaitUntil(() => draft.IsCompleted);
        var changes = draft.Result!.Recording.Changes;
        Assert.IsGreaterThan(1_500, changes.Count);
        Assert.IsTrue(changes.Zip(changes.Skip(1)).All(static pair => pair.First.Number < pair.Second.Number));
        Assert.IsNull(changes.First(static change => change.Kind == nameof(ChangeKind.Write)).NewValue, "What the app does not confirm any more has no value.");
        RecordingFile.Write(draft.Result.Recording);
    }

    [TestMethod]
    [DataRow(760, true)]
    [DataRow(400, false)]
    public void TheDialogSaysWhatTheFileHas(int width, bool isDark)
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(new SizeF64(width, 640), isDark ? Theme.Nocturne : Theme.Aubade, app);
        app.Do(static test => test.Find("save").Click());
        bench.WaitUntil(() => bench.HasRow("TextBlock #price 39"));
        bench.App.PressKey(Key.S, KeyModifiers.Control);
        bench.WaitUntil(() => bench.App.Exists(Role.Dialog));
        bench.App.Find(Role.CheckBox, static node => node.Name!.StartsWith("Values", StringComparison.Ordinal)).Click();
        bench.App.FinishMotion();
        bench.App.Verify($"{width}.{(isDark ? "dark" : "light")}");
    }

    /// <summary>Uses an app with a secret, saves it with the chosen texts, and gets the JSON.</summary>
    private static string SaveWith(string[] pressed)
    {
        using var app = new WatchedApp("Shop", static () =>
        {
            var name = new State<string>("");
            return new Window("Shop") { Content = new VStack(new TextBox().Text(name).Id("name"), new TextBlock("Your basket"), new PasswordBox().Id("code"), new Button("Save").Id("save")) };
        });
        using var bench = new InspectorBench(app);
        app.Do(static test =>
        {
            test.Find("name").Click();
            test.Type("melody");
            test.PressKey(Key.M);
            test.Find("code").Click();
            test.Type("hunter2");
            test.PressKey(Key.H);
        });
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.{RecordingFile.Extension}");
        try
        {
            Save(bench, path, pressed);
            return Encoding.UTF8.GetString(Unpack(File.ReadAllBytes(path)));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void Save(InspectorBench bench, string path, params string[] pressed)
    {
        bench.App.PressKey(Key.S, KeyModifiers.Control);
        bench.WaitUntil(() => bench.App.Exists(Role.Dialog));
        foreach (var part in pressed)
        {
            bench.App.Find(Role.CheckBox, node => node.Name!.StartsWith(part, StringComparison.Ordinal)).Click();
        }

        bench.App.Find(Role.Button, "Save").Click();
        bench.WaitUntil(() => bench.App.System.Dialogs.Open.Count > 0);
        bench.App.System.Dialogs.Answer(path);
        bench.WaitUntil(() => File.Exists(path) && new FileInfo(path).Length > 0 && !bench.App.Exists(Role.Dialog));
    }

    private static void Refuses(byte[] file, string expected) => Assert.Contains(expected, Assert.ThrowsExactly<InvalidDataException>(() => RecordingFile.Read(new MemoryStream(file))).Message);

    private static byte[] Pack(string json)
    {
        var file = new MemoryStream();
        using (var packed = new GZipStream(file, CompressionLevel.Fastest))
        {
            packed.Write(Encoding.UTF8.GetBytes(json));
        }

        return file.ToArray();
    }

    private static byte[] Unpack(byte[] file)
    {
        using var unpacked = new GZipStream(new MemoryStream(file), CompressionMode.Decompress);
        var json = new MemoryStream();
        unpacked.CopyTo(json);
        return json.ToArray();
    }
}
