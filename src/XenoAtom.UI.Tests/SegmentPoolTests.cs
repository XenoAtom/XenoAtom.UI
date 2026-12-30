// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Scenes;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The memory of pictures stays while it is needed again and again, and goes back after it.</summary>
[TestClass]
public sealed class SegmentPoolTests
{
    private const int Kilobyte = 1024;
    private static readonly TimeSpan s_frame = TimeSpan.FromMilliseconds(17);

    [TestMethod]
    [DoNotParallelize] // It counts allocations.
    public void AFewFramesThatChangeAll_AllocateNothingAfterARest()
    {
        var number = new State<int>(0);
        var rest = new State<int>(0);
        using var app = Show(number, rest);
        Assert.AreEqual(0, app.Allocations(() =>
        {
            for (var i = 0; i < 5; i++)
            {
                app.Run(() => number.Value = (number.Value + 1) % 10);
                app.Advance(s_frame);
            }

            for (var i = 0; i < 40; i++)
            {
                app.Run(() => rest.Value = (rest.Value + 1) % 10);
                app.Advance(s_frame);
            }
        }));
    }

    [TestMethod]
    public void AWindowThatWasFullOfText_GivesTheMemoryBack_WhenItIsEmpty()
    {
        var number = new State<int>(0);
        var rest = new State<int>(0);
        using var app = Show(number, rest);
        var pool = app.Window.Segments;
        for (var i = 1; i < 10; i++)
        {
            app.Run(() => number.Value = i);
            app.Advance(s_frame);
        }

        var full = pool.UsedSize + pool.FreeSize;
        Assert.IsGreaterThan(500 * Kilobyte, full);
        app.Run(() => number.Value = -1);
        ChangeTheRest(200);
        Assert.IsLessThan(100 * Kilobyte, pool.UsedSize + pool.FreeSize);

        // It is not only one time so.
        app.Run(() => number.Value = 1);
        ChangeTheRest(5);
        Assert.IsGreaterThan(100 * Kilobyte, pool.UsedSize + pool.FreeSize);
        app.Run(() => number.Value = -1);
        ChangeTheRest(200);
        Assert.IsLessThan(100 * Kilobyte, pool.UsedSize + pool.FreeSize);

        void ChangeTheRest(int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                app.Run(() => rest.Value = (rest.Value + 1) % 10);
                app.Advance(s_frame);
            }
        }
    }

    [TestMethod]
    public void WhatWasInUseTogether_Stays_AndNotMore()
    {
        var pool = new SegmentPool();
        var segments = Enumerable.Range(0, 4).Select(_ => Create(pool)).ToArray();
        var most = pool.UsedSize;
        foreach (var segment in segments[1..])
        {
            segment.Release();
        }

        // Only one of four is in use, and the next frames can need the other three.
        Assert.AreEqual(most, pool.UsedSize + pool.FreeSize);
        for (var round = 0; round < 10; round++)
        {
            var next = Enumerable.Range(0, 3).Select(_ => Create(pool)).ToArray();
            Assert.AreEqual((most, 0L), (pool.UsedSize, pool.FreeSize), "The same ones come again.");
            Array.ForEach(next, static segment => segment.Release());
            pool.EndScene();
        }

        EndScenes(pool);
        Assert.AreEqual(most / 2, pool.UsedSize + pool.FreeSize, "As much as is in use stays, such as for another theme.");
        segments[0].Release();
        EndScenes(pool);
        Assert.AreEqual(0, pool.UsedSize + pool.FreeSize);
    }

    [TestMethod]
    public void TheSegmentOfAPictureThatIsMadeAgain_StaysToo()
    {
        var pool = new SegmentPool();
        long all = 0;
        for (var round = 0; round < 10; round++)
        {
            var segments = Enumerable.Range(0, 7).Select(_ => Create(pool)).ToArray();

            // A group is recorded again, and one of its pictures is the same as before: for a moment there are eight.
            pool.AddLast(segments[0]);
            var again = pool.Rent();
            Record(again);
            Assert.AreSame(segments[0], pool.Share(again));
            segments[0].Release();
            pool.EndGroup();
            if (round == 0)
            {
                all = pool.UsedSize + pool.FreeSize;
            }

            Assert.AreEqual(all, pool.UsedSize + pool.FreeSize, $"round {round}");
            Array.ForEach(segments, static segment => segment.Release());
            Assert.AreEqual(all, pool.UsedSize + pool.FreeSize, $"round {round}");
            pool.EndScene();
        }

        EndScenes(pool);
        Assert.AreEqual(0, pool.UsedSize + pool.FreeSize);
    }

    /// <summary>Makes as many scenes as it takes until nobody counts what was before.</summary>
    internal static void EndScenes(SegmentPool pool)
    {
        for (var i = 0; i < 128; i++)
        {
            pool.EndScene();
        }
    }

    private static Segment Create(SegmentPool pool)
    {
        var segment = pool.Rent();
        Record(segment);
        return pool.Fit(segment);
    }

    private static void Record(Segment segment)
    {
        for (var i = 0; i < 2000; i++)
        {
            segment.Recorder.FillRect(RectF64.FromSize(i, 0, 1, 1), Colors.Black);
        }
    }

    /// <summary>Shows 600 texts with a number, which are hidden when it is negative, and a text that changes alone.</summary>
    private static TestApplication Show(State<int> number, State<int> rest)
    {
        var texts = Enumerable.Range(0, 600).Select(i => new TextBlock(() => $"{i} with the number {number.Value}") { Width = 180 }.IsVisible(() => number.Value >= 0));
        return new TestApplication(() => new Window("Test") { Width = 1920, Height = 1080, Content = new VStack(new TextBlock(() => $"{rest.Value}"), new WrapStack([.. texts])) });
    }
}
