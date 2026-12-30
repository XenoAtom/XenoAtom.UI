// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What <see cref="TestApplication.Explore(Func{Window}, int, int)"/> finds in an application, and what the message says.</summary>
[TestClass]
public sealed class ExploreTests
{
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

    private static TestFailedException Fails(Func<Window> create, TestOptions? options = null)
        => Assert.ThrowsExactly<TestFailedException>(() => TestApplication.Explore(create, seed: 1, actions: 400, options ?? new TestOptions { RecordFolder = null }));

    private sealed class Forgetful(Func<int> count, bool changesSize) : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(20, changesSize ? 20 + (count() % 5) : 20));

        protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, !changesSize && count() % 2 == 1 ? ThemeColor.Fault : ThemeColor.Accent);
    }
}
