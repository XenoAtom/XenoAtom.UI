// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery;
using Gallery.Shell;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>
/// Motion never makes a control late. Each control of the Gallery runs twice, with motion and without, and both get the same actions. What a person sees change in the first frame without motion
/// also changes in the first frame with it, a screen reader hears the same at once, and in the end both look the same.
/// </summary>
[TestClass]
public sealed class FirstFrameTests
{
    // A person sees a tenth of a change.
    private const double Least = .1;

    private static readonly PointF64 s_outside = new(590, 390);

    private static readonly (string Name, Action<TestApplication> Act)[] s_actions =
    [
        ("pointer comes", static app => app.MovePointer(GetCenter(app))),
        ("button goes down", static app => app.PointerDown()),
        ("button goes up", static app => app.PointerUp()),
        ("Down", static app => app.PressKey(Key.Down)),
        ("Escape", static app => app.PressKey(Key.Escape)),
        ("pointer leaves", static app => app.MovePointer(s_outside)),
        ("Tab", static app => app.PressKey(Key.Tab)),
        ("Space", static app => app.PressKey(Key.Space)),
        ("Right", static app => app.PressKey(Key.Right)),
        ("Escape again", static app => app.PressKey(Key.Escape)),
    ];

    public static IEnumerable<object[]> Stages => PageList.All.Where(static page => page.Stage is not null).Select(static page => new object[] { page.Name });

    [TestMethod]
    [DynamicData(nameof(Stages))]
    public void AnAction_IsSeenInTheNextFrame(string page)
    {
        var still = Play(page, hasMotion: false);
        var moving = Play(page, hasMotion: true);
        var wrong = new List<string>();
        for (var i = 0; i < s_actions.Length; i++)
        {
            var name = s_actions[i].Name;
            var (all, seen) = (GetChange(still[i].Before, still[i].First), GetChange(moving[i].Before, moving[i].First));
            if (seen < all * Least)
            {
                wrong.Add(FormattableString.Invariant($"{name}: the first frame has only {seen / all:P1} of the change"));
            }

            if (still[i].Tree != moving[i].Tree)
            {
                wrong.Add($"{name}: another tree");
            }

            if (GetChange(still[i].End, moving[i].End) != 0)
            {
                wrong.Add($"{name}: another end");
            }
        }

        Assert.IsEmpty(wrong, string.Join("\n", wrong));
    }

    /// <summary>Does all actions one after the other, with a pause in which everything arrives.</summary>
    private static Step[] Play(string page, bool hasMotion)
    {
        // A caret begins to blink with the first frame that has it, and this can be another one.
        using var app = new TestApplication(
            () => new Window("Test") { Width = 600, Height = 400, Content = new VStack(CreateControl(page)) { Padding = new InsetsF64(16) } },
            new TestOptions { HasMotion = hasMotion, WaitsForImages = true, SystemSettings = new() { CaretBlinkTime = TimeSpan.Zero } });
        return Array.ConvertAll(s_actions, action =>
        {
            // A photo comes when its file is read, which has nothing to do with the action.
            app.WaitForImages();
            var before = app.Capture();
            action.Act(app);

            // Very many items are sorted on another thread, which has nothing to do with the motion either.
            app.WaitUntil(() => app.FindAll<ItemsView>().All(static list => !list.Visual.IsArranging));
            var (first, tree) = (app.Capture(), app.GetTree());
            app.Advance(TimeSpan.FromMilliseconds(600));
            return new Step(before, first, app.Capture(), tree);
        });
    }

    /// <summary>Creates what a page shows. A value that changes by itself has no end, so it stands still here.</summary>
    private static Visual CreateControl(string page)
    {
        var stage = PageList.Find(page)!.Stage!();
        if (Array.Find(stage.Knobs, static knob => knob.Name == "Runs by itself") is { Editor: Switch runs })
        {
            runs.IsOn = false;
        }

        return stage.Control;
    }

    private static PointF64 GetCenter(TestApplication app) => ((Panel)app.Window.Content!).Children[0].GetSeenBounds().Center;

    /// <summary>Gets how much two pictures differ: the sum over all pixels. Two that only fade into each other differ a little at each soft edge, which nobody sees.</summary>
    private static double GetChange(Drawing.Bitmap left, Drawing.Bitmap right)
    {
        var first = left.Pixels;
        var second = right.Pixels;
        long sum = 0;
        for (var i = 0; i < first.Length; i++)
        {
            sum += Math.Abs(first[i] - second[i]);
        }

        return sum;
    }

    private sealed record Step(Drawing.Bitmap Before, Drawing.Bitmap First, Drawing.Bitmap End, string Tree);
}
