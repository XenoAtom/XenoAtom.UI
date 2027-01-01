// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>An engine with a device of its own, which finishes an image only when a test wants it.</summary>
internal interface IPlayedFeed
{
    /// <summary>Gets the view's engine.</summary>
    SceneEngine<(int, int, int)> Engine { get; }

    /// <summary>Gets how often an image was asked for.</summary>
    int Asked { get; }

    /// <summary>Gets what was asked for last.</summary>
    ((int, int, int) Color, Size32 Size) Last { get; }

    /// <summary>Gets how many images there are, and how many were released.</summary>
    (int Created, int Released) Images { get; }

    /// <summary>Gets how often the engine was made and released.</summary>
    (int Created, int Released) Lives { get; }

    /// <summary>Gets whether an image was asked for that is not finished.</summary>
    bool IsBegun { get; }

    /// <summary>Gets or sets whether each image is drawn as soon as it was asked for.</summary>
    bool IsQuick { get; set; }

    /// <summary>Draws the image that was asked for, and waits for its GPU.</summary>
    bool Finish();

    void Break(Exception exception);

    /// <summary>Ends the image that was asked for last once more, after something else.</summary>
    bool EndAgain(Action meanwhile);

    /// <summary>Gets what the engine knew when it was asked whether its images are opaque.</summary>
    (int, int, int) StateOfOpaque { get; }

    /// <summary>Makes the exception of a lost device, of the one of the engine.</summary>
    Exception CreateLoss();
}

/// <summary>What an engine with its own device sees, the same for each GPU.</summary>
internal static class FeedChecks
{
    public static readonly (int, int, int) Red = (200, 30, 20);
    public static readonly (int, int, int) Green = (20, 160, 40);
    public static readonly (int, int, int) Blue = (10, 20, 220);

    /// <summary>The window asks for one image at a time, shows what is finished, and rests when nothing changes.</summary>
    public static void ShowsWhatIsFinished(IPlayedFeed feed, TestOptions options, Func<int, int, (int, int, int)> read, Func<int> countFrames)
    {
        var color = new State<(int, int, int)>(Red);
        var label = new State<string>("One");
        var view = new SceneView<(int, int, int)>(() => color.Value, feed.Engine) { Width = 101, Height = 67 };
        using var app = TestApplication.Show(new VStack(view, new TextBlock(() => label.Value)) { HorizontalAlignment = HorizontalAlignment.Start, Margin = new InsetsF64(20) }, options);
        Assert.AreEqual((1, (Red, new Size32(101, 67))), (feed.Asked, feed.Last));
        Assert.AreEqual(SceneStatus.Waiting, view.Status);

        // The engine has not finished, and the window goes on.
        var frames = countFrames();
        app.Run(() => label.Value = "Two");
        Assert.AreEqual((frames + 1, 1), (countFrames(), feed.Asked));
        Assert.AreNotEqual(Red, read(40, 40));

        Assert.IsTrue(feed.Finish());
        app.WaitUntil(() => read(40, 40) == Red);
        Assert.AreEqual(Red, read(20, 20));
        Assert.AreEqual(Red, read(120, 86));
        Assert.AreNotEqual(Red, read(121, 86));
        app.WaitUntil(() => view.Status == SceneStatus.Shown);

        // Two other states while it draws: it gets only the last one.
        app.Run(() => color.Value = Green);
        Assert.AreEqual((2, Green), (feed.Asked, feed.Last.Color));
        app.Run(() => color.Value = Red);
        app.Run(() => color.Value = Blue);
        Assert.AreEqual(2, feed.Asked);
        Assert.AreEqual(Red, read(40, 40));
        Assert.IsTrue(feed.Finish());
        app.WaitUntil(() => read(40, 40) == Green);
        app.WaitUntil(() => feed.Asked == 3);
        Assert.AreEqual(Blue, feed.Last.Color);
        Assert.IsTrue(feed.Finish());
        app.WaitUntil(() => read(40, 40) == Blue);

        // Nothing runs while nothing changes.
        app.Advance(TimeSpan.FromSeconds(1));
        frames = countFrames();
        app.Advance(TimeSpan.FromSeconds(5));
        Assert.AreEqual((frames, 3), (countFrames(), feed.Asked));
        Assert.IsLessThanOrEqualTo(3, feed.Images.Created);
    }

    /// <summary>Until there is an image of the new size, the last one fills the place. Images of another size are released.</summary>
    public static void FollowsTheSize(IPlayedFeed feed, TestOptions options, Func<int, int, (int, int, int)> read)
    {
        var view = new SceneView<(int, int, int)>(feed.Engine) { State = Red, Width = 100, Height = 66 };
        using var app = TestApplication.Show(new VStack(view) { HorizontalAlignment = HorizontalAlignment.Start, Margin = new InsetsF64(20) }, options);
        feed.Finish();
        app.WaitUntil(() => read(40, 40) == Red);
        app.Run(() => (view.Width, view.State) = (300, Green));
        Assert.AreEqual((2, (Green, new Size32(300, 66))), (feed.Asked, feed.Last));
        Assert.AreEqual(Red, read(300, 40));
        app.Run(() => view.Width = 200);
        Assert.AreEqual(2, feed.Asked);

        // One that comes too late is better than none.
        feed.Finish();
        app.WaitUntil(() => read(200, 40) == Green);
        app.WaitUntil(() => feed.Asked == 3);
        Assert.AreEqual(new Size32(200, 66), feed.Last.Size);
        feed.Finish();
        app.WaitUntil(() => feed.Images.Released == 2);
        Assert.AreEqual(Green, read(219, 40));
        Assert.AreNotEqual(Green, read(220, 40));
    }

    /// <summary>An engine that never finishes stops neither the window nor the end of its view.</summary>
    public static void ALostImage_StopsNobody(IPlayedFeed feed, TestOptions options)
    {
        var isShown = new State<bool>(true);
        var view = new SceneView<(int, int, int)>(feed.Engine) { State = Red };
        using var app = TestApplication.Show(new ComputedVisual(() => isShown.Value ? view : new TextBlock("Gone")), options);
        app.Run(() => view.State = Green);
        app.Run(() => isShown.Value = false);
        app.Advance(TimeSpan.FromSeconds(1));
        app.WaitUntil(() => feed.Lives == (1, 1));
        Assert.AreEqual((1, 1), feed.Images);
        Assert.IsFalse(feed.Finish(), "Nobody shows it any more.");

        app.Run(() => isShown.Value = true);
        Assert.AreEqual(((2, 1), (2, 1)), (feed.Lives, feed.Images));
    }

    public static void AnErrorOfItsThread_CostsTheView(IPlayedFeed feed, TestOptions options, Func<int, int, (int, int, int)> read)
    {
        var view = new SceneView<(int, int, int)>(feed.Engine) { State = Red };
        using var app = TestApplication.Show(view, options);
        Task.Run(() => feed.Break(new InvalidOperationException("The other device is gone"))).Wait();
        app.WaitUntil(() => view.Status == SceneStatus.Failed);
        Assert.AreEqual("The other device is gone", view.Error!.Message);
        app.WaitUntil(() => feed.Lives == (1, 1));
        app.Run(view.Retry);
        app.WaitUntil(() => feed.Asked == 2);
        feed.Finish();
        app.WaitUntil(() => read(40, 40) == Red);
        Assert.Throws<InvalidOperationException>(() => feed.Finish(), "It has ended already.");
    }

    /// <summary>The other device says nothing about the one of the windows.</summary>
    public static void TheLossOfItsDevice_CostsTheView(IPlayedFeed feed, TestOptions options, Func<object> getDevice)
    {
        var view = new SceneView<(int, int, int)>(feed.Engine) { State = Red };
        using var app = TestApplication.Show(view, options);
        Assert.AreEqual(Red, feed.StateOfOpaque, "It has its state from the beginning.");
        var device = getDevice();
        for (var i = 1; i < 4; i++)
        {
            feed.Break(feed.CreateLoss());
            app.WaitUntil(() => view.Status == SceneStatus.Failed && feed.Lives.Released == i);
            app.Run(view.Retry);
            app.WaitUntil(() => feed.Lives.Created == i + 1);
        }

        Assert.AreEqual(device, getDevice());
    }

    /// <summary>A call that comes twice, and late, is not one for the next time that the image is used.</summary>
    public static void ALateSecondEnd_IsRefused(IPlayedFeed feed, TestOptions options)
    {
        var view = new SceneView<(int, int, int)>(feed.Engine) { State = Red, IsRunning = true };
        using var app = TestApplication.Show(view, options);
        Assert.ThrowsExactly<InvalidOperationException>(() => feed.EndAgain(() =>
        {
            // Until each of the three was used again
            for (var i = 0; i < 20; i++)
            {
                feed.Finish();
                app.WaitUntil(() =>
                {
                    app.Advance(TimeSpan.FromSeconds(1) / 60);
                    return feed.IsBegun;
                });
            }
        }));
        Assert.IsTrue(feed.Finish(), "The right one still counts.");
    }

    public static void AToolGetsTheImage(IPlayedFeed feed, TestOptions options)
    {
        feed.IsQuick = true;
        var view = new SceneView<(int, int, int)>(feed.Engine) { State = Red, Width = 100, Height = 100 };
        using var app = TestApplication.Show(new VStack(view) { HorizontalAlignment = HorizontalAlignment.Start }, options);
        Check(Red);
        view.State = Green;
        Check(Green);

        void Check((int, int, int) color)
        {
            var task = app.Inspector.RenderAsync(default);
            while (!task.Wait(1))
            {
                app.Advance(TimeSpan.Zero);
            }

            var bitmap = task.Result.Bitmap!;
            var pixel = bitmap.Pixels[((50 * bitmap.Stride) + (50 * 4))..];
            Assert.AreEqual(color, bitmap.Format == BitmapFormat.Bgra8Srgb ? (pixel[2], pixel[1], pixel[0]) : (pixel[0], pixel[1], pixel[2]));
        }
    }

    /// <summary>One image after the other, and none of them costs memory.</summary>
    public static void WhileItRuns_NothingIsAllocated(IPlayedFeed feed, TestOptions options, Func<long> getAllocated)
    {
        var view = new SceneView<(int, int, int)>(feed.Engine) { State = Red, IsRunning = true, Width = 200, Height = 100 };
        using var app = TestApplication.Show(new VStack(view), options);
        Advance(200);
        var least = long.MaxValue;
        for (var i = 0; i < 3; i++)
        {
            var before = getAllocated();
            Advance(60);
            least = Math.Min(least, getAllocated() - before);
        }

        Assert.AreEqual(0, least);
        Assert.IsLessThanOrEqualTo(3, feed.Images.Created);

        void Advance(int images)
        {
            // All images can be on their way through a GPU that other programs use too. The frames go on meanwhile, so the test gives it time.
            var (last, start) = (feed.Asked, Stopwatch.GetTimestamp());
            for (var end = last + images; feed.Asked < end;)
            {
                app.Advance(TimeSpan.FromSeconds(1) / 60);
                if (feed.IsBegun)
                {
                    feed.Finish();
                }

                if (feed.Asked != last)
                {
                    (last, start) = (feed.Asked, Stopwatch.GetTimestamp());
                }
                else
                {
                    Thread.Sleep(1);
                    Assert.IsLessThan(10, Stopwatch.GetElapsedTime(start).TotalSeconds, $"The engine gets no image any more after {last}: {view.Status}, {view.Error}");
                }
            }
        }
    }
}
