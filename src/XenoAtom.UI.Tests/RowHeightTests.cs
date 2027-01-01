// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A list keeps the heights of the rows that somebody has seen. When all rows look different, those out of view have other ones too.</summary>
[TestClass]
public sealed partial class RowHeightTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Names_ThatComeOrGo_ChangeTheRowsOutOfView(bool names)
    {
        Verify(Create(names), Create(!names), list => list.ShowsNames = !names);

        static NavigationList<int> Create(bool names) => new(new State<int>(1), Enumerable.Range(0, 100).ToArray())
        {
            Width = 200,
            Height = 90,
            ShowsNames = names,
            ItemIcon = static _ => Icons.Folder,
            ItemGroup = static place => $"Group {place / 4:00}",
        };
    }

    [TestMethod]
    public void AnotherGroupHeader_ChangesThoseOutOfView()
    {
        Verify(Create(20), Create(60), static list => list.GroupHeader = GetHeader(60));

        static ListView<int, int> Create(double height) => new(new BindableList<int>(Enumerable.Range(0, 100)), static item => item)
        {
            ItemContent = static (item, _) => new TextBlock(() => $"Row {item.Value}"),
            Width = 200,
            Height = 90,
            ItemGroup = static item => $"Group {item / 4:00}",
            GroupHeader = GetHeader(height),
        };

        static Func<State<ListGroup>, Visual> GetHeader(double height) => group => new TextBlock(() => group.Value.Name) { Height = height };
    }

    [TestMethod]
    [DataRow(TextWrapping.NoWrap, TextWrapping.Wrap)]
    [DataRow(TextWrapping.Wrap, TextWrapping.NoWrap)]
    public void LinesThatWrap_ChangeThoseOutOfView(TextWrapping before, TextWrapping after)
    {
        Verify(Create(before), Create(after), list => list.Wrapping = after);

        static LogView Create(TextWrapping wrapping)
        {
            var lines = new LogDocument();
            LogViewTests.AddLines(lines, 100);
            return new LogView(lines) { Width = 120, Height = 90, Wrapping = wrapping, IsFollowing = false };
        }
    }

    /// <summary>
    /// The scroll viewer keeps the answers for several widths, and the list the heights for two. So the viewer can have an answer that the list would not give again, because it knows
    /// fewer rows for this width now.
    /// </summary>
    [TestMethod]
    public void AWidth_ThatComesBack_HasTheExtentOfTheRows()
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 40)), static item => item) { ItemContent = static (item, _) => new TextBlock("A row").Height(() => item.Value < 20 ? 20 : 50) };
        var panel = new AskingPanel(list) { Place = 200 };
        using var app = TestApplication.Show(panel);
        app.Run(() => list.ScrollPart.ScrollTo(new PointF64(0, 10_000), Motion.None));
        app.Run(() => list.ScrollPart.ScrollTo(default, Motion.None));
        foreach (var width in (ReadOnlySpan<double>)[160, 120, 200, 160, 120, 200])
        {
            app.Run(() => panel.Place = width);
            Assert.AreEqual(list.Rows.GetPlace(list.Rows.Count).Top + list.Rows.Padding.Bottom, list.ScrollPart.Extent.Height, .5, $"{width}");
        }
    }

    /// <summary>Changes the look of all rows after somebody has seen them. The list knows only those in view then, and is as high as one that looks so from the start when all are seen again.</summary>
    private static void Verify<T>(T list, T other, Action<T> change)
        where T : ItemsView
    {
        using var app = TestApplication.Show(new HStack(list, other));
        SeeAll(list);
        SeeAll(other);
        Assert.IsTrue(list.Rows.IsKnown(80));
        Assert.AreNotEqual(other.ScrollPart.Extent.Height, list.ScrollPart.Extent.Height);
        app.Run(() => change(list));
        Assert.IsTrue(list.Rows.IsKnown(0));
        Assert.IsFalse(list.Rows.IsKnown(80));
        SeeAll(list);
        Assert.AreEqual(other.ScrollPart.Extent.Height, list.ScrollPart.Extent.Height);

        void SeeAll(T list)
        {
            for (var top = 0d; top <= list.ScrollPart.Extent.Height; top += 60)
            {
                app.Run(() => list.ScrollPart.ScrollTo(new PointF64(0, top), Motion.None));
            }

            app.Run(() => list.ScrollPart.ScrollTo(default, Motion.None));
        }
    }

    /// <summary>Asks for the size in three widths, and takes one of them. A layout that looks for the best place does so.</summary>
    private sealed partial class AskingPanel : Visual
    {
        private readonly Visual _child;

        public AskingPanel(Visual child) => AddChild(_child = child);

        [Bindable]
        public partial double Place { get; set; }

        protected override SizeHints OnMeasure(MeasureContext context)
        {
            foreach (var width in (ReadOnlySpan<double>)[200, 160, 120])
            {
                context.Measure(_child, new LayoutConstraints(width, 90));
            }

            return new(new SizeF64(200, 90));
        }

        protected override void OnArrange(ArrangeContext context)
            => context.Arrange(_child, RectF64.FromSize(0, 0, Place, 90), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }
}
