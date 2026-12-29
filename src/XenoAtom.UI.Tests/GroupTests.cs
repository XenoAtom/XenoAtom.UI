// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Visuals share pictures. Whoever looks at the window must not see how.</summary>
[TestClass]
public sealed class GroupTests
{
    [TestMethod]
    public void ManyVisuals_HaveSeveralGroups()
    {
        var rows = Enumerable.Range(0, 100).Select(static _ => new HStack([.. Enumerable.Range(0, 30).Select(static _ => new Probe(3, 3))])).ToArray();
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 400, Content = new VStack([.. rows]) });
        Assert.IsTrue(rows.All(static row => row.StartsGroup));

        var probes = rows.SelectMany(static row => row.Children.ToArray()).Cast<Probe>().ToArray();
        Array.ForEach(probes, static probe => probe.Take());
        ((Probe)rows[7].Children[3]).Fill = ThemeColor.Signal;
        app.Turn();
        Assert.AreEqual(30, probes.Sum(static probe => probe.Take().Rendered), "One group is recorded again.");
    }

    [TestMethod]
    public void Groups_KeepTheOrderOfDrawing()
    {
        // The second visual has a group of its own, and lies between the first and the third one.
        var middle = new Pile([.. Enumerable.Range(0, 30).Select(static _ => new Probe(20, 20) { Fill = ThemeColor.Signal })]);
        var (below, above) = (new Probe(30, 30), new Probe(10, 10) { Fill = ThemeColor.Fault });
        using var app = new TestApplication(() => new Window("Test") { Width = 40, Height = 40, Content = new Pile(below, middle, above) });
        Assert.IsTrue(middle.StartsGroup);
        var picture = app.Capture();
        var theme = app.Application.Theme;
        AssertColor(theme[ThemeColor.Fault], picture, 5);
        AssertColor(theme[ThemeColor.Signal], picture, 15);
        AssertColor(theme[ThemeColor.Accent], picture, 25);
        AssertColor(theme[ThemeColor.Plate], picture, 35);

        static void AssertColor(Color expected, Bitmap picture, int position)
        {
            var pixel = new PictureRecorder().ToBitmap(new Size32(1, 1), new RenderOptions { Background = expected });
            Assert.AreEqual(Convert.ToHexString(pixel.Pixels), Convert.ToHexString(picture.GetRow(position).Slice(position * pixel.Pixels.Length, pixel.Pixels.Length)), $"{position}");
        }
    }

    /// <summary>
    /// Changes a tree at random, and compares each state with a new application that shows the same tree. This finds a run that should have run, and a
    /// group that has kept something.
    /// </summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(5)]
    [DataRow(6)]
    public void RandomChanges_EndAsANewWindow(int seed)
    {
        var random = new Random(seed);
        var root = new Model(0);
        for (var i = 0; i < 120; i++)
        {
            Change();
        }

        // A thread runs one application at a time, so the new windows come after this one.
        var steps = new List<(Model Model, string Tree, Bitmap Picture)>();
        Visual? shown = null;
        using (var app = new TestApplication(() => CreateWindow(shown = root.Create())))
        {
            for (var step = 0; step < 60; step++)
            {
                for (var i = random.Next(1, 12); i > 0; i--)
                {
                    Change();
                }

                app.Turn();
                steps.Add((root.Copy(), Write(shown!), app.Capture()));
            }
        }

        foreach (var (step, (model, tree, picture)) in steps.Index())
        {
            Visual? expected = null;
            using var fresh = new TestApplication(() => CreateWindow(expected = model.Create()));
            Assert.AreEqual(Write(expected!), tree, $"Step {step}");
            Assert.IsTrue(fresh.Capture().Pixels.SequenceEqual(picture.Pixels), $"The pictures differ in step {step}.");
        }

        Window CreateWindow(Visual content) => new("Test") { Width = 300, Height = 300, Content = content };

        void Change()
        {
            var all = root.All().ToList();
            var model = all[random.Next(all.Count)];
            switch (random.Next(9))
            {
                case 0 or 1 or 2:
                    model.Insert(random.Next(model.Children.Count + 1), new Model(random.Next(4)));
                    break;
                case 3 when model.Children.Count > 0:
                    model.RemoveAt(random.Next(model.Children.Count));
                    break;
                case 4:
                    model.Set(static (visual, value) => visual.Margin = new InsetsF64(value), random.Next(4), 0);
                    break;
                case 5:
                    model.Set(static (visual, value) => visual.HorizontalAlignment = (HorizontalAlignment)value, random.Next(5), 1);
                    break;
                case 6:
                    model.Set(static (visual, value) => visual.Use(Themes[value]), random.Next(Themes.Length), 2);
                    break;
                case 7:
                    model.Set(static (visual, value) => visual.Use(new ButtonStyle { Height = 10 + value }), random.Next(20), 3);
                    break;
                case 8:
                    model.Set(static (visual, value) => visual.IsEnabled = value == 0, random.Next(2), 4);
                    break;
            }
        }

        static string Write(Visual visual)
            => $"{visual.GetType().Name} {visual.Position} {visual.Size}\n" + string.Concat(visual.UntrackedChildren.ToArray().Select(Write));
    }

    private static Theme[] Themes { get; } = [Theme.Nocturne, Theme.Aubade, Theme.Marcato, Theme.Nocturne with { Density = Density.Compact }];

    /// <summary>All visuals in the same place, the last one on top.</summary>
    private sealed class Pile(params ReadOnlySpan<Visual> children) : Panel(children);

    /// <summary>Says how a visual is made, and changes it together with the one that is shown.</summary>
    private sealed class Model(int kind)
    {
        private readonly (Action<Visual, int> Set, int Value)?[] _properties = new (Action<Visual, int>, int)?[5];
        private Visual? _visual;

        public List<Model> Children { get; } = [];

        public IEnumerable<Model> All() => Children.SelectMany(static child => child.All()).Prepend(this);

        public Model Copy()
        {
            var copy = new Model(kind);
            _properties.CopyTo(copy._properties, 0);
            copy.Children.AddRange(Children.Select(static child => child.Copy()));
            return copy;
        }

        public Visual Create()
        {
            Visual[] children = [.. Children.Select(static child => child.Create())];
            _visual = kind switch
            {
                0 => new VStack(children) { Spacing = 2 },
                1 => new HStack(children) { Spacing = 2 },
                2 => new Pile([new Probe(9, 9), .. children]),
                _ => new Pile([new Button("Go"), .. children]),
            };
            foreach (var property in _properties)
            {
                property?.Set(_visual, property.Value.Value);
            }

            return _visual;
        }

        public void Insert(int index, Model child)
        {
            Children.Insert(index, child);
            (_visual as Panel)?.Insert(index + Own, child.Create());
        }

        public void RemoveAt(int index)
        {
            Children.RemoveAt(index);
            if (_visual is Panel panel)
            {
                panel.Remove(panel.Children[index + Own]);
            }
        }

        public void Set(Action<Visual, int> set, int value, int place)
        {
            _properties[place] = (set, value);
            if (_visual is not null)
            {
                set(_visual, value);
            }
        }

        // The visuals that it has before those of the children.
        private int Own => kind < 2 ? 0 : 1;
    }
}
