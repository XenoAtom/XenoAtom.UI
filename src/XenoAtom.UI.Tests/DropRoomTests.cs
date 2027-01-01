// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The rows of a list make room for what somebody drags, and it lands there.</summary>
[TestClass]
public sealed class DropRoomTests
{
    private const double Height = 24;

    private static readonly TimeSpan s_frame = TimeSpan.FromSeconds(1 / 60d);

    [TestMethod]
    [DataRow(true, 3.02, "b c d a e f")]
    [DataRow(true, 2.98, "b c a d e f")]
    [DataRow(false, 3.02, "a b c d p e f")]
    [DataRow(false, 2.98, "a b c p d e f")]
    public void WhileTheRowsGlide_TheSlotStays_ForAHandThatRests(bool isOwn, double row, string expected)
    {
        var (source, list) = (CreateItems("p q r"), CreateItems("a b c d e f"));
        var (from, to) = (Create(source), Create(list));
        using var app = Show(from, to);

        // Near the middle of a row, where the least error takes another slot. In one of the two the slot lies above the pointer, and the row that was there is not.
        Start(app, isOwn ? Place(to, 0) : Place(from, 0));
        var place = Place(to, row);
        app.MovePointer(place);
        app.Advance(s_frame);
        var slot = GetSlot(to);
        for (var i = 0; i < 60; i++)
        {
            // A hand is never quite still.
            app.MovePointer(new PointF64(place.X + (i % 2), place.Y));
            app.Advance(s_frame);
            Assert.AreEqual(slot, GetSlot(to), $"in frame {i}");
        }

        app.PointerUp();
        Assert.AreEqual(expected, string.Join(' ', list));
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(-1)]
    public void WhileThePointerGoesOn_TheSlotGoesOnlyTheSameWay(int direction)
    {
        var (from, to) = (Create(CreateItems("p q r")), Create(CreateItems("a b c d e f")));
        using var app = Show(from, to);
        Start(app, Place(from, 0));
        var (start, places) = (Place(to, direction > 0 ? 0 : 5), new List<double>());
        for (var i = 0; i < 5 * Height; i++)
        {
            app.MovePointer(new PointF64(start.X, start.Y + (i * direction)));
            app.Advance(s_frame);
            if (places.Count == 0 || places[^1] != GetSlot(to).Top)
            {
                places.Add(GetSlot(to).Top);
            }
        }

        CollectionAssert.AreEqual(places.OrderBy(top => top * direction).ToList(), places);
        Assert.AreEqual(places.Count, places.Distinct().Count());
        Assert.IsGreaterThan(4, places.Count);
    }

    private static BindableList<string> CreateItems(string items) => new(items.Split(' '));

    private static ListView<string, string> Create(BindableList<string> items)
        => new ListView<string, string>(items, static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value), RowHeight = Height, Width = 160 }
            .CanMoveItems()
            .DragItems(static rows => new DragData(string.Join(' ', rows)) { Allowed = DropEffect.Move })
            .DropBetweenItems((DropEvent e, int index, string text) =>
            {
                if (items.Contains(text))
                {
                    e.Effect = DropEffect.None;
                    return;
                }

                items.Insert(index, text);
            });

    private static TestApplication Show(params Visual[] visuals)
        => new(() => new Window("Test") { Width = 400, Height = 300, Content = new HStack(visuals) { Spacing = 16 } }, new TestOptions { HasMotion = true });

    private static void Start(TestApplication app, PointF64 place)
    {
        app.MovePointer(place);
        app.PointerDown();
    }

    /// <summary>Gets the middle of a row in the window, or a place further down in it.</summary>
    private static PointF64 Place(ItemsView list, double row)
    {
        var origin = list.Rows.GetPositionInWindow();
        return new PointF64(origin.X + 40, origin.Y + list.Rows.GetPlace(0).Top + ((row + .5) * Height));
    }

    /// <summary>Gets where the layout has put the slot, without its way there.</summary>
    private static RectF64 GetSlot(ItemsView list)
    {
        var slot = list.Rows.Children.ToArray().OfType<RowSlot>().Single();
        Assert.IsTrue(slot.IsOpen);
        return new RectF64(slot.Position, slot.Size);
    }
}
