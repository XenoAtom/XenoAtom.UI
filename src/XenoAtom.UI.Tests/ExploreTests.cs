// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What <see cref="TestApplication.Explore(Func{Window}, int, int)"/> finds in an application, and what the message says.</summary>
[TestClass]
public sealed class ExploreTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void AnExceptionAfterThreeClicks_IsFoundWithThreeActions()
    {
        var failure = Fails(static () =>
        {
            var count = 0;
            return new Window("Test")
            {
                Content = new VStack(new Button("Good"), new TextBlock("Text"), new Button("Bad").Click(() => count = ++count == 3 ? throw new NotSupportedException("Three times") : count)),
            };
        });
        Assert.IsInstanceOfType<NotSupportedException>(failure.InnerException);
        Assert.Contains("fails after 3 actions of the seed 1: Three times", failure.Message);
        Assert.AreEqual(3, failure.Message.Split('\n').Count(static line => line.StartsWith("  ", StringComparison.Ordinal)), failure.Message);
        Assert.DoesNotContain("Good", failure.Message);

        // The same seed gives the same message.
        Assert.AreEqual(failure.Message, Fails(static () =>
        {
            var count = 0;
            return new Window("Test")
            {
                Content = new VStack(new Button("Good"), new TextBlock("Text"), new Button("Bad").Click(() => count = ++count == 3 ? throw new NotSupportedException("Three times") : count)),
            };
        }).Message);
    }

    [TestMethod]
    public void AChangeByAnotherThread_IsNoForgottenUpdate()
    {
        // It comes in the middle of the check, which lays out everything again.
        TestApplication.Explore(
            static () =>
            {
                var (count, dispatcher) = (new State<int>(0), Application.Current.Dispatcher);
                return new Window("Test") { Content = new VStack(new TextBlock(() => new string('a', count.Value % 40)), new Meddler(() => dispatcher.Post(() => count.Value++))) };
            },
            seed: 1,
            actions: 20);
    }

    [TestMethod]
    public void AReportOfABackgroundTask_IsNoFrameWithoutAReason()
    {
        var (text, begun, told, done) = (new State<string>("One"), new SemaphoreSlim(0), new SemaphoreSlim(0), new SemaphoreSlim(0));
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(new TextBlock(() => text.Value), new TaskList()) });
        var explorer = new Explorer(app, new UpdateCheck(app.Inspector), looksAtFocus: false);
        app.Run(() => BackgroundTask.Start(app.Window, "Copy", async task =>
        {
            await begun.WaitAsync(task.CancellationToken);
            task.Report(.5);
            told.Release();
            await done.WaitAsync(task.CancellationToken);
        }));
        explorer.VerifyRest();

        // The work is still silent, so it is no reason.
        text.Value = "Two";
        Assert.ThrowsExactly<TestFailedException>(explorer.VerifyRest);

        // The thread of the work tells it between an action and the look whether the application is quiet.
        var frames = app.FrameCount;
        begun.Release();
        Assert.IsTrue(told.Wait(TimeSpan.FromSeconds(30), TestContext.CancellationToken));
        explorer.VerifyRest();
        Assert.IsGreaterThan(frames, app.FrameCount);

        // Its end comes in the same way.
        var loop = app.Application.Loop;
        (frames, var posts) = (app.FrameCount, loop.OtherPosts);
        done.Release();
        Assert.IsTrue(SpinWait.SpinUntil(() => loop.OtherPosts != posts, TimeSpan.FromSeconds(30)));
        explorer.VerifyRest();
        Assert.IsGreaterThan(frames, app.FrameCount);
    }

    [TestMethod]
    public void AForgottenUpdate_IsFound()
    {
        // Its size and its color depend on something that no run can see.
        Assert.Contains("an update was forgotten", Fails(static () => CreateForgetful(changesSize: true)).Message);
        Assert.Contains("something was not drawn again", Fails(static () => CreateForgetful(changesSize: false)).Message);

        static Window CreateForgetful(bool changesSize)
        {
            // The analyzer would see a property.
            var count = 0;
            return new Window("Test") { Content = new VStack(new Button("Go").Click(() => count++), new Forgetful(() => count, changesSize)) };
        }
    }

    [TestMethod]
    public void AFocusThatNobodySees_IsFound()
        => Assert.Contains("nobody can see it", Fails(static () => new Window("Test")
        {
            Content = new VStack(new Button("Seen"), new VStack(new Button("Cut off") { Height = 30, Margin = new InsetsF64(0, 40, 0, 0) }) { Height = 20, ClipToBounds = true }),
        }).Message);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AForgottenUpdate_IsFoundBesideSomethingThatBlinks(bool isInAnotherWindow)
    {
        Assert.Contains("something was not drawn again", Fails(() =>
        {
            var count = 0;
            var lamp = new Lamp();
            var window = new Window("Test") { Content = new VStack(new Button("Go").Click(() => count++), new Forgetful(() => count, changesSize: false), isInAnotherWindow ? "" : lamp) };
            if (isInAnotherWindow)
            {
                Application.Current.Dispatcher.Post(() => Application.Current.Show(new Window("Second") { Content = lamp }));
            }

            return window;
        }).Message);
    }

    [TestMethod]
    public void AFocusBehindSomething_IsFound()
        => Assert.Contains("nobody can see it", Fails(static () => new Window("Test")
        {
            Content = new VStack(new Button("Seen"), new ZStack(new Button("Covered") { Width = 80, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, new Probe(200, 100))),
        }).Message);

    [TestMethod]
    public void AChangeOfTheSystemThatFails_IsInTheList()
    {
        var failure = Fails(static () => new Window("Test") { Content = new TextBlock(static () => Application.Current.SystemSettings.IsDark is null ? "" : throw new NotSupportedException()) });
        Assert.Contains("fails after 1 actions", failure.Message);
        Assert.Contains("the system is", failure.Message);
    }

    [TestMethod]
    public void TheShorterList_HasTheSameFailure()
    {
        // The first failure needs a click before. Without it, another one comes.
        var failure = Fails(static () =>
        {
            var hasClicked = false;
            var button = new Button("Go").Click(() => hasClicked = true);
            button.OnPreviewKeyDown((_, ref e) =>
            {
                if (e.Key == Key.Tab)
                {
                    throw hasClicked ? new InvalidOperationException("After a click") : new ArgumentException("Without one");
                }
            });
            return new Window("Test") { Content = button };
        }, seed: 3);
        var first = failure.InnerException!.Message;
        Assert.Contains(first, failure.Message);
        Assert.AreEqual(first == "After a click", failure.Message.Contains("click at", StringComparison.Ordinal) || failure.Message.Contains("Press", StringComparison.Ordinal), failure.Message);
    }

    [TestMethod]
    public void Keys_GoToTheActiveWindow()
    {
        var wrong = 0;
        TestApplication.Explore(() =>
        {
            var main = new Window("Main") { Content = new Button("One") };
            var second = new Window("Second") { Content = new Button("Two") };
            foreach (var window in new[] { main, second })
            {
                window.OnPreviewKeyDown((_, ref _) => wrong += window.IsActive ? 0 : 1);
            }

            Application.Current.Dispatcher.Post(() => Application.Current.Show(second));
            return main;
        }, seed: 1, actions: 200);
        Assert.AreEqual(0, wrong);
    }

    [TestMethod]
    public void AFailureThatNeedsTheChecksBetween_IsRepeated()
    {
        // Each check lays out everything again, and the fourth layout fails.
        var failure = Fails(static () =>
        {
            var layouts = 0;
            return new Window("Test") { Content = new VStack(new Forgetful(() => ++layouts > 4 ? throw new NotSupportedException("Too many") : 0, changesSize: true)) };
        });
        Assert.DoesNotContain("something from the run before", failure.Message);
        Assert.Contains("Too many", failure.Message);
    }

    [TestMethod]
    public void AHintThatOpensWhileAListScrolls_IsNoForgottenUpdate() => TestApplication.Explore(static () => new Window("Test")
    {
        Width = 200,
        Height = 120,
        Content = new ScrollViewer(new VStack([.. Enumerable.Range(0, 40).Select(static row => new Button($"Row {row}").Tooltip($"Hint {row}"))])),
    }, seed: 30, actions: 100);

    [TestMethod]
    public void AKeyThatTakesTheKeyboardFromAField_IsRight() => TestApplication.Explore(static () =>
    {
        var button = new Button("Next");
        var field = new TextBox { Name = "Digit" };
        field.OnPreviewKeyDown((_, ref e) =>
        {
            if (e.Key == Key.A)
            {
                button.Focus();
            }
        });
        return new Window("Test") { Content = new VStack(field, button) };
    }, seed: 1, actions: 400);

    [TestMethod]
    public void AModelThatIsShared_IsSaid()
    {
        var count = 0;
        var failure = Fails(() => new Window("Test") { Content = new Button("Go").Click(() => count = ++count == 3 ? throw new NotSupportedException("Once") : count) });
        Assert.Contains("something from the run before", failure.Message);
    }

    [TestMethod]
    public void AFailure_LeavesARecordOfTheShortestList()
    {
        var folder = Directory.CreateTempSubdirectory("XenoAtom.UI.").FullName;
        try
        {
            var failure = Fails(static () => new Window("Test") { Content = new Button("Go").Click(static () => throw new NotSupportedException()) }, new TestOptions { RecordFolder = folder });
            var record = Directory.GetFiles(folder, "record.md", SearchOption.AllDirectories).Single();
            Assert.Contains(Path.GetDirectoryName(record)!, failure.Message);
            Assert.IsTrue(File.Exists(Path.Combine(Path.GetDirectoryName(record)!, "changes.txt")));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void AnAppThatEnds_IsRight() => TestApplication.Explore(static () => new Window("Test") { Content = new Button("Quit").Click(static () => Application.Current.Shutdown()) }, seed: 1, actions: 50);

    [TestMethod]
    public void TheArguments_AreChecked()
    {
        Assert.ThrowsExactly<ArgumentNullException>(static () => TestApplication.Explore(null!, 1, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => TestApplication.Explore(static () => new Window("Test"), 1, -1));
    }

    private static TestFailedException Fails(Func<Window> create, TestOptions? options = null, int seed = 1)
        => Assert.ThrowsExactly<TestFailedException>(() => TestApplication.Explore(create, seed, actions: 400, options ?? new TestOptions { RecordFolder = null }));

    /// <summary>Something that blinks.</summary>
    private sealed class Lamp : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(10, 10));

        protected override void OnRender(DrawContext context)
        {
            using (context.Pulsing(Pulse.Blink(new Motion(TimeSpan.FromSeconds(1)))))
            {
                context.Fill(context.Bounds, ThemeColor.Signal);
            }
        }
    }

    /// <summary>Another thread does something while this is measured.</summary>
    private sealed class Meddler(Action act) : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context)
        {
            // The pool could run it on this thread.
            var thread = new Thread(new ThreadStart(act));
            thread.Start();
            thread.Join();
            return new SizeHints(new SizeF64(10, 10));
        }
    }

    private sealed class Forgetful(Func<int> count, bool changesSize) : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(20, changesSize ? 20 + (count() % 5) : 20));

        protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, !changesSize && count() % 2 == 1 ? ThemeColor.Fault : ThemeColor.Accent);
    }
}
