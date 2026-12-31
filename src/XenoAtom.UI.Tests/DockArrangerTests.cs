// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Docking;

namespace XenoAtom.UI.Tests;

/// <summary>Which place each group of a layout gets.</summary>
[TestClass]
public sealed class DockArrangerTests
{
    private const double Seam = 4;

    private static readonly RectF64 s_room = new(0, 0, 1000, 600);

    private static DockLayout Ide => new DockLayout(new DockGroup("a.cs", "b.cs"))
        .WithTools(DockSide.Left, DockSplit.Column("files", "outline"), 200)
        .WithTools(DockSide.Bottom, "problems", 100);

    [TestMethod]
    public void Sides_HaveTheirLength_AndTheDocumentsTheRest()
    {
        var room = new Room();
        var arranger = new DockArranger(room);
        arranger.Arrange(Ide, s_room, Seam, 1);
        Assert.AreEqual(new RectF64(204, 0, 1000, 496), arranger.Documents);
        Assert.AreEqual(new RectF64(204, 500, 1000, 600), Place(arranger, "problems"));
        Assert.AreEqual(new RectF64(0, 0, 200, 298), Place(arranger, "files"));
        Assert.AreEqual(new RectF64(0, 302, 200, 600), Place(arranger, "outline"));

        // The corner belongs to the problems then.
        arranger.Arrange(Ide.WithCorners(DockCorners.Bottom), s_room, Seam, 1);
        Assert.AreEqual(new RectF64(0, 500, 1000, 600), Place(arranger, "problems"));
        Assert.AreEqual(496, Place(arranger, "outline").Bottom);
    }

    [TestMethod]
    public void WhatIsNotSeen_HasNoPlace()
    {
        var room = new Room();
        var arranger = new DockArranger(room);
        room.Gone.Add("files");
        arranger.Arrange(Ide, s_room, Seam, 1);
        Assert.AreEqual(new RectF64(0, 0, 200, 600), Place(arranger, "outline"), "The tool of a plugin that is not there leaves no hole.");
        Assert.AreEqual(3, arranger.Groups.Count);

        arranger.Arrange(Ide.Close("outline"), s_room, Seam, 1);
        Assert.AreEqual(0, arranger.Documents.Left);
        arranger.Arrange(Ide.Fold("problems", true), s_room, Seam, 1);
        Assert.AreEqual(600, arranger.Documents.Bottom);
        arranger.Arrange(Ide.Maximize("a.cs"), s_room, Seam, 1);
        Assert.AreEqual(s_room, Place(arranger, "a.cs"));
        Assert.AreEqual(0, arranger.Seams.Count);
    }

    [TestMethod]
    public void Move_ChangesOnlyBothNeighbors()
    {
        var arranger = new DockArranger(new Room());
        var layout = new DockLayout(DockSplit.Row("a", "b", "c", "d"));
        arranger.Arrange(layout, new RectF64(0, 0, 1012, 600), Seam, 1);
        var seam = arranger.Seams.Single(seam => seam.First == 1);
        Assert.AreEqual(250, seam.Length);
        layout = arranger.Move(layout, seam, 400);
        arranger.Arrange(layout, new RectF64(0, 0, 1012, 600), Seam, 1);
        CollectionAssert.AreEqual(new[] { 250d, 400, 100, 250 }, arranger.Groups.Select(group => group.Bounds.Width).ToArray());

        // It stops where the neighbor has its smallest size.
        layout = arranger.Move(layout, arranger.Seams.Single(seam => seam.First == 1), 4000);
        arranger.Arrange(layout, new RectF64(0, 0, 1012, 600), Seam, 1);
        Assert.AreEqual(50, Place(arranger, "c").Width);
    }

    [TestMethod]
    public void ASmallWindow_TakesFromTheSidesFirst()
    {
        var arranger = new DockArranger(new Room());
        var layout = Ide.WithTools(DockSide.Right, "locals", 300);
        arranger.Arrange(layout, new RectF64(0, 0, 400, 600), Seam, 1);
        Assert.AreEqual(120, arranger.Documents.Width);

        // The larger one gives more.
        Assert.AreEqual(114, Place(arranger, "files").Width);
        Assert.AreEqual(158, Place(arranger, "locals").Width);

        // Without any room nothing is negative.
        arranger.Arrange(layout, new RectF64(0, 0, 30, 10), Seam, 1);
        Assert.IsTrue(arranger.Groups.All(group => group.Bounds is { Width: >= 0, Height: >= 0 }));
    }

    [TestMethod]
    [DataRow(1d)]
    [DataRow(1.25)]
    public void RandomLayouts_FillTheRoom(double scale)
    {
        var random = new Random(3);
        var room = new Room { Gone = { "pane3", "pane7" } };
        var arranger = new DockArranger(room);
        var layout = DockLayout.Empty;
        var expected = new Dictionary<DockKey, bool>();
        for (var i = 0; i < 20_000; i++)
        {
            layout = DockLayoutRandomTests.Change(random, layout, expected).Layout;

            // So much room that all fit, and then nearly none.
            foreach (var bounds in new[] { new RectF64(8, 16, 4008, 3016), new RectF64(0, 0, random.Next(900), random.Next(700)) })
            {
                arranger.Arrange(layout, bounds, Seam, scale);
                if (Check(arranger, layout, bounds, isLarge: bounds.Width > 1000) is { } problem)
                {
                    Assert.Fail($"Action {i}, {bounds}: {problem}\n{layout}\n{string.Join('\n', arranger.Groups)}");
                }
            }
        }
    }

    private static string? Check(DockArranger arranger, DockLayout layout, RectF64 bounds, bool isLarge)
    {
        var places = arranger.Groups.Select(group => group.Bounds).Concat(arranger.Seams.Select(seam => seam.Bounds)).ToList();
        if (arranger.IsEmpty)
        {
            places.Add(arranger.Documents);
        }

        if (places.Any(place => !(place.Width >= -1e-9) || !(place.Height >= -1e-9)))
        {
            return "a negative size";
        }

        if (arranger.Seams.Any(seam => !(seam.Min <= seam.Length + 1e-9) || !(seam.Length <= seam.Max + 1e-9)))
        {
            return "a seam that is outside of its own limits";
        }

        if (!isLarge)
        {
            return null;
        }

        if (places.Any(place => place.Left < bounds.Left - 1e-9 || place.Top < bounds.Top - 1e-9 || place.Right > bounds.Right + 1e-9 || place.Bottom > bounds.Bottom + 1e-9))
        {
            return "a place outside of the room";
        }

        for (var i = 0; i < places.Count; i++)
        {
            for (var j = 0; j < i; j++)
            {
                if (Math.Min(places[i].Right, places[j].Right) - Math.Max(places[i].Left, places[j].Left) > 1e-6 && Math.Min(places[i].Bottom, places[j].Bottom) - Math.Max(places[i].Top, places[j].Top) > 1e-6)
                {
                    return $"{places[i]} is over {places[j]}";
                }
            }
        }

        // Together they are the whole room, except where two seams of sides meet.
        var area = places.Sum(place => place.Width * place.Height);
        if (Math.Abs(area - (bounds.Width * bounds.Height)) > (4 * Seam * Seam) + 1e-3)
        {
            return $"a hole of {(bounds.Width * bounds.Height) - area}";
        }

        return arranger.Groups.Any(group => group.Bounds.Width < 50 - 1 || group.Bounds.Height < 40 - 1) ? "a group that is too small" : null;
    }

    private static RectF64 Place(DockArranger arranger, DockKey key) => arranger.Groups.Single(group => group.Group.IndexOf(key) >= 0).Bounds;

    private sealed class Room : IDockRoom
    {
        public HashSet<DockKey> Gone { get; } = [];

        public bool IsThere(DockKey key) => !Gone.Contains(key);

        public SizeF64 GetMinSize(DockGroup group) => new(50, 40);
    }
}
