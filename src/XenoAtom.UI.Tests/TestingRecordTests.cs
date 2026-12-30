// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a test leaves behind when it fails.</summary>
[TestClass]
public sealed class TestingRecordTests
{
    private string _folder = "";

    [TestInitialize]
    public void CreateFolder() => _folder = Directory.CreateTempSubdirectory("XenoAtom.UI.").FullName;

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    [DataRow(TestThreads.One)]
    [DataRow(TestThreads.Two)]
    public void AFailure_LeavesARecord(TestThreads threads)
    {
        var count = new State<int>(0);
        Assert.ThrowsExactly<NotSupportedException>(() =>
        {
            using var app = Show(new VStack(new TextBlock(() => $"Clicked {count.Value} times"), new Button("Go").Click(() => count.Value++)), threads);
            app.Find(Role.Button).Click();
            app.Resize(new SizeF64(300, 200));
            app.Find(Role.Button).Press();
            throw new NotSupportedException("The test does not like it");
        });
        var record = FindRecord();
        Assert.AreEqual("TestingRecordTests.AFailure_LeavesARecord", Path.GetFileName(record));
        Assert.Contains("Clicked 2 times", Read(record, "tree.txt"));
        Assert.Contains("Clicked 1 times", Read(record, "tree-before.txt"));
        Assert.Contains("Press", Read(record, "changes.txt"));
        Assert.AreEqual(new Size32(300, 200), Bitmap.Load(Path.Combine(record, "window-1.png")).Size);
        var text = Read(record, "record.md");
        Assert.Contains("| 0 ms | PointerPressed Left at ", text);
        Assert.Contains("resize a window to 300,200", text);
        Assert.Contains("Press Button", text);
        Assert.DoesNotContain("is missing", text);
    }

    [TestMethod]
    public void WithoutTheChanges_ItIsShorter()
    {
        Assert.ThrowsExactly<NotSupportedException>(() =>
        {
            using var app = new TestApplication(static () => new Window("Test") { Content = new Button("Go") }, new TestOptions { RecordFolder = _folder, RecordsChanges = false });
            app.Find(Role.Button).Click();
            throw new NotSupportedException();
        });
        CollectionAssert.AreEquivalent(new[] { "record.md", "tree.txt", "window-1.png" }, Directory.GetFiles(FindRecord()).Select(Path.GetFileName).ToArray());
    }

    [TestMethod]
    public void ATestThatPasses_LeavesNone()
    {
        using (var app = Show(new Button("Go")))
        {
            Assert.ThrowsExactly<TestFailedException>(() => app.Find(Role.Dialog));
        }

        Assert.IsEmpty(Directory.GetFileSystemEntries(_folder));
    }

    [TestMethod]
    public void AnAppInACatch_IsNoFailure()
    {
        try
        {
            throw new NotSupportedException();
        }
        catch (NotSupportedException)
        {
            using var app = Show(new Button("Go"));
            app.Find(Role.Button).Click();
        }

        Assert.IsEmpty(Directory.GetFileSystemEntries(_folder));
    }

    [TestMethod]
    public void AFailureOfTheWindowThread_ThatOnlyTheEndSees_LeavesARecord()
    {
        var app = Show(new Button("Go"), TestThreads.Two);
        app.Platform.Do(static () => throw new NotSupportedException());
        Assert.ThrowsExactly<NotSupportedException>(app.Dispose);
        Assert.Contains("Button \"Go\"", Read(FindRecord(), "tree.txt"));
    }

    [TestMethod]
    public void ARecord_HasNoSecret()
    {
        const string secret = "hunter2";
        Assert.ThrowsExactly<NotSupportedException>(() =>
        {
            using var app = Show(new VStack(new TextBox { Name = "User" }, new PasswordBox { Name = "Password" }));
            app.Find(Role.TextBox).Focus();
            app.Type("ada");
            var password = app.Find(Role.PasswordBox);
            password.Focus();
            app.Type(secret);
            password.Fill(secret);
            throw new NotSupportedException($"The password is {secret}");
        });
        var record = FindRecord();
        foreach (var file in Directory.GetFiles(record))
        {
            Assert.DoesNotContain(secret, Encoding.UTF8.GetString(File.ReadAllBytes(file)), Path.GetFileName(file));
        }

        // Its letters are not there one by one either.
        var text = Read(record, "record.md");
        Assert.Contains("text Commit \"a\"", text);
        Assert.Contains("KeyDown D", text);
        Assert.Contains("text Commit of a secret", text);
        foreach (var key in new[] { "KeyDown H", "KeyDown U", "KeyDown D2", "\"h\"", "\"2\"" })
        {
            Assert.DoesNotContain(key, text);
        }
    }

    [TestMethod]
    public void AnAppThatHasFailed_StillLeavesWhatItCan()
    {
        var fails = false;
        Assert.ThrowsExactly<NotSupportedException>(() =>
        {
            using var app = Show(new VStack(new Button("Go"), new Failing(() => fails)));
            fails = true;
            app.Find(Role.Button).Hover();
        });
        var text = Read(FindRecord(), "record.md");
        Assert.Contains("The tree is missing", text);

        // Nobody can ask what is a secret any more, so there is no picture either.
        Assert.Contains("The picture is missing", text);
        Assert.Contains("`changes.txt`", text);
    }

    [TestMethod]
    public void OnlyTheLastActions_AreInIt()
    {
        using var app = Show(new Button("Go"));
        for (var i = 0; i < 70; i++)
        {
            app.Find(Role.Button).Hover();
            app.LeavePointer();
        }

        var record = app.SaveRecord(_folder);
        Assert.AreEqual(record, FindRecord());
        Assert.Contains("The first 40 actions are left out.", Read(record, "record.md"));
        Assert.AreEqual(100, Read(record, "record.md").Split('\n').Count(static line => line.StartsWith("| 0 ms", StringComparison.Ordinal)));
        Assert.AreNotEqual(record, app.SaveRecord(_folder));
    }

    private static string Read(string record, string file) => File.ReadAllText(Path.Combine(record, file));

    private string FindRecord() => Path.GetDirectoryName(Directory.GetFiles(_folder, "record.md", SearchOption.AllDirectories).Single())!;

    private TestApplication Show(Visual content, TestThreads threads = TestThreads.One)
        => new(() => new Window("Test") { Content = content }, new TestOptions { RecordFolder = _folder, RecordsChanges = true, Threads = threads });

    private sealed class Failing(Func<bool> fails) : Visual
    {
        protected internal override void Describe(ref Semantics semantics)
        {
            if (fails())
            {
                throw new NotSupportedException();
            }
        }
    }
}
