// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Whether a picture has a secret is a question to the frame that it shows, and not to what the application has become since.</summary>
[TestClass]
public sealed class TestingSecretFrameTests
{
    private string _folder = "";

    [TestInitialize]
    public void CreateFolder() => _folder = Directory.CreateTempSubdirectory("XenoAtom.UI.").FullName;

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    [DataRow(TestThreads.One)]
    [DataRow(TestThreads.Two)]
    public void ASecretThatComesWithTheNextTurn_IsCovered(TestThreads threads) => AssertSame(color =>
    {
        var panel = new VStack("Public");
        using var app = Show(panel, threads);
        app.Application.Dispatcher.Post(() => panel.Add(new Field(color)));
        return app.Capture();
    });

    [TestMethod]
    public void AWindowThatHasClosed_IsNotInTheRecordOfAnother() => AssertSame(color =>
    {
        using var app = Show(new Field(color));
        app.Application.Show(new Window("Second") { Width = 200, Height = 150, Content = "Public" });
        app.Turn();
        app.Window.Close();
        return Bitmap.Load(Path.Combine(app.SaveRecord(_folder), "window-1.png"));
    });

    [TestMethod]
    public void AFrameThatIsOlderThanTheScene_IsCovered() => AssertSame(color =>
    {
        var panel = new VStack(new Field(color));
        using var app = Show(panel);
        app.ChangeState(WindowState.Hidden);
        panel.Remove(panel.Children[0]);
        panel.Add("Public");

        // A tool wants a picture, so there is a new scene, and nobody shows it.
        _ = app.Inspector.RenderAsync(default);
        app.Turn();
        var record = app.SaveRecord(_folder);
        var picture = Path.Combine(record, "window-1.png");
        Assert.IsTrue(!File.Exists(picture) || BitmapComparison.Compare(app.Capture(), Bitmap.Load(picture)).IsEqual);
        return app.Capture();
    });

    [TestMethod]
    public void ASecretThatNobodyCouldAsk_IsCoveredWhileItFades() => AssertSame(color =>
    {
        var isOpen = new State<bool>(true);
        var field = new Field(color);
        using var app = Show(new VStack(new If(() => isOpen.Value, () => new VStack(field)).Transition(Transition.Fade, Motion.Quarter)));
        app.FinishMotion();
        field.Fails = true;
        app.Window.InvalidateScene();
        app.Turn();
        isOpen.Value = false;
        app.Turn();
        app.Advance(TimeSpan.FromMilliseconds(40));
        return app.Capture();
    });

    [TestMethod]
    public void AKeyThatGoesUpInAnotherField_IsStillOne()
    {
        var other = new TextBox { Name = "User" };
        var password = new PasswordBox { Name = "Password" };
        using var app = Show(new VStack(other, password), record: true);
        app.Find(Role.PasswordBox).Focus();
        Send(InputEventKind.KeyDown, isRepeat: false);
        app.Find(Role.TextBox).Focus();
        other.OnPreviewKeyDown((_, ref _) => other.Text += "x");
        Send(InputEventKind.KeyDown, isRepeat: true);
        Send(InputEventKind.KeyUp, isRepeat: false);
        var record = app.SaveRecord(_folder);
        foreach (var file in new[] { "record.md", "changes.txt" })
        {
            var text = File.ReadAllText(Path.Combine(record, file));
            Assert.DoesNotContain("KeyDown J", text, file);
            Assert.DoesNotContain("KeyUp J", text, file);
            Assert.DoesNotContain("Key J", text, file);
        }

        // Later the same key is one like the others.
        Send(InputEventKind.KeyDown, isRepeat: false);
        Assert.Contains("KeyDown J", File.ReadAllText(Path.Combine(app.SaveRecord(_folder), "record.md")));

        void Send(InputEventKind kind, bool isRepeat) => app.Send(new InputEvent { Kind = kind, Key = Key.J, IsRepeat = isRepeat });
    }

    [TestMethod]
    public void WhatStillLoads_NamesNothingInASecret()
    {
        using var app = Show(new Field(ThemeColor.Ink, () =>
        {
            var state = new AsyncState<string>(static _ => new TaskCompletionSource<string>().Task);
            return new TextBlock(() => state.Value.TryGetValue(out var text) ? text : "") { Name = "hunter2" };
        }));
        var message = Assert.ThrowsExactly<TestFailedException>(() => app.WaitUntil(static () => false, TimeSpan.Zero)).Message;
        Assert.Contains("still load", message);
        Assert.DoesNotContain("hunter2", message);
    }

    /// <summary>Plays the same with two secrets. When a picture tells something of them, it is not the same.</summary>
    private static void AssertSame(Func<ThemeColor, Bitmap> play)
    {
        var comparison = BitmapComparison.Compare(play(ThemeColor.Ink), play(ThemeColor.Signal));
        Assert.IsTrue(comparison.IsEqual, $"{comparison}");
    }

    private static TestApplication Show(Visual content, TestThreads threads = TestThreads.One, bool record = false)
        => new(() => new Window("Test") { Width = 200, Height = 150, Content = content }, new TestOptions { Threads = threads, RecordsChanges = record });

    private sealed class Field : Visual
    {
        public Field(ThemeColor color, Func<Visual>? create = null) => AddChild(create?.Invoke() ?? new Probe(60, 40) { Fill = color });

        public bool Fails { get; set; }

        protected internal override void Describe(ref Semantics semantics)
            => (semantics.Role, semantics.IsSecret) = Fails ? throw new NotSupportedException() : (Role.PasswordBox, true);
    }
}
