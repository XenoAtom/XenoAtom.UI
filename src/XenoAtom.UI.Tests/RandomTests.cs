// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>
/// Changes a tree at random, and compares it with a new application that starts with the same tree. This finds a run that should have run, a group that
/// has kept something, and a place that depends on what was there before.
/// </summary>
/// <remarks>
/// An action is four numbers that mean something in each tree, so any part of a list of actions can be played too. When a comparison fails, the test
/// uses this to make the list as short as possible. The variable <c>XAUI_RANDOM</c> sets the number of actions and a seed for a long run.
/// </remarks>
[TestClass]
public sealed class RandomTests
{
    private const int StepsPerCheck = 8;

    // "100000,7" are 100,000 actions, others than with "100000,6".
    internal static (int Actions, int Seed) Settings { get; } = Environment.GetEnvironmentVariable("XAUI_RANDOM") is { } text
        ? text.Split(',') is [var actions, var seed] ? (Parse(actions), Parse(seed)) : (Parse(text), 0)
        : (5000, 0);

    [TestMethod]
    [DataRow(1, 1, false)]
    [DataRow(2, 1.25, false)]
    [DataRow(3, 1.5, false)]
    [DataRow(4, 1, true)]
    [DataRow(5, 1.25, true)]
    public void RandomActions_EndAsANewWindow(int seed, double scale, bool hasPopups)
    {
        // Many short lives and not a single one: each starts with another tree, and a failure has a short list.
        const int ActionsPerLife = 200;
        seed += Settings.Seed * 10;
        for (var life = 0; life * 3 * ActionsPerLife < Settings.Actions; life++)
        {
            var random = new Random(unchecked((seed * 1_000_003) + life));
            var actions = Enumerable.Range(0, ActionsPerLife).Select(_ => new RandomAction(random.Next(1 << 20), random.Next(1 << 20), random.Next(1 << 20), random.Next(1 << 20))).ToList();
            var start = random.Next(ActionsPerLife / 2);
            if (FindFailure(start, actions, scale, hasPopups, StepsPerCheck) is not { } failure)
            {
                continue;
            }

            actions = Shorten(ref start, actions[..failure.Actions], scale, hasPopups);
            failure = FindFailure(start, actions, scale, hasPopups, actions.Count) ?? failure;
            Assert.Fail($"Seed {seed}, scale {scale}, life {life}: {actions.Count} actions, the first {start} before the start.\n{Describe(start, actions)}\n{failure.Message}");
        }
    }

    private static int Parse(string number) => int.Parse(number, CultureInfo.InvariantCulture);

    /// <summary>Plays the actions, and compares what is there after some of them with new applications.</summary>
    /// <returns>The number of actions after which something was different, or <see langword="null"/>.</returns>
    private static (int Actions, string Message)? FindFailure(int start, List<RandomAction> actions, double scale, bool hasPopups, int stepsPerCheck)
    {
        var world = new RandomWorld { Scale = scale };
        foreach (var action in actions.Take(start))
        {
            world.Apply(action, app: null);
        }

        // A thread runs one application at a time, so the new ones come after this one.
        var states = new List<(int Actions, RandomWorld World, Seen? Seen, SeenPopups? Popups)>();
        try
        {
            using var app = CreateApplication(world, hasPopups);
            world.OpenLayers();
            app.Turn();
            for (var i = start; i < actions.Count; i++)
            {
                world.Apply(actions[i], app);
                app.Turn();
                if (hasPopups)
                {
                    SeenPopups.Verify(app);
                }

                if (i == actions.Count - 1 || (i - start) % stepsPerCheck == stepsPerCheck - 1)
                {
                    states.Add((i + 1, world.Copy(), hasPopups ? null : Seen.Create(app, world), hasPopups ? SeenPopups.Create(app, world) : null));
                }
            }
        }
        catch (Exception exception) when (hasPopups || exception is not UnitTestAssertException)
        {
            return (actions.Count, exception.ToString());
        }

        foreach (var (count, copy, state, popups) in states)
        {
            using var app = CreateApplication(copy, hasPopups);
            copy.OpenLayers();
            app.Turn();
            if ((popups is null ? Seen.Create(app, copy).Compare(state!) : SeenPopups.Create(app, copy).Compare(popups)) is { } message)
            {
                return (count, message);
            }
        }

        return null;
    }

    /// <summary>
    /// Starts an application. Without popups all layers stay in its window. A layer that has once got a window of its own keeps it, so its place says what
    /// was before.
    /// </summary>
    private static TestApplication CreateApplication(RandomWorld world, bool hasPopups)
        => new(world.CreateWindow, new TestOptions { Scale = world.Scale, Features = new TestOptions().Features & ~(hasPopups ? PlatformFeatures.None : PlatformFeatures.Popups) });

    /// <summary>Leaves out actions as long as the rest still fails, first many at once and then one by one.</summary>
    private static List<RandomAction> Shorten(ref int start, List<RandomAction> actions, double scale, bool hasPopups)
    {
        for (var size = actions.Count / 2; size > 0; size /= 2)
        {
            for (var i = 0; i + size <= actions.Count;)
            {
                var fewer = actions.ToList();
                fewer.RemoveRange(i, size);
                var newStart = start - Math.Clamp(start - i, 0, size);
                if (FindFailure(newStart, fewer, scale, hasPopups, int.MaxValue) is null)
                {
                    i += size;
                    continue;
                }

                (start, actions) = (newStart, fewer);
            }
        }

        return actions;
    }

    private static string Describe(int start, List<RandomAction> actions)
    {
        var (world, text) = (new RandomWorld(), new StringBuilder());
        for (var i = 0; i < actions.Count; i++)
        {
            text.Append(i < start ? "  before " : "  then ").AppendLine(world.Apply(actions[i], app: null));
        }

        return text.ToString();
    }

    /// <summary>What can be seen of an application.</summary>
    private sealed record Seen(string Tree, string Hits, byte[] Pixels, int Width, int BytesPerPixel)
    {
        public static Seen Create(TestApplication app, RandomWorld world)
        {
            var tree = new StringBuilder();
            Write(world.Shown!, 0);
            foreach (var layer in app.Window.Layers)
            {
                Write(layer, 0);
            }

            var hits = new StringBuilder();
            for (var y = 5; y < 300; y += 29)
            {
                for (var x = 5; x < 300; x += 29)
                {
                    hits.Append(GetPath(app.Window, app.Window.View!.Scenes.Front.HitTest(new PointF64(x, y)))).Append(' ');
                }

                hits.AppendLine();
            }

            var picture = app.Capture();
            return new Seen(tree.ToString(), hits.ToString(), picture.Pixels.ToArray(), picture.Size.Width, picture.Pixels.Length / (picture.Size.Width * picture.Size.Height));

            void Write(Visual visual, int depth)
            {
                tree.Append(' ', depth * 2).Append(CultureInfo.InvariantCulture, $"{visual.GetType().Name} {visual.Position} {visual.Size} {(visual.IsCollapsed ? "collapsed" : "")}").AppendLine();
                if (!visual.IsCollapsed)
                {
                    foreach (var child in visual.UntrackedChildren)
                    {
                        Write(child, depth + 1);
                    }
                }
            }
        }

        public string? Compare(Seen other)
            => Tree != other.Tree ? $"Expected:\n{Tree}\nActual:\n{other.Tree}"
                : Hits != other.Hits ? $"The pointer finds other visuals. Expected:\n{Hits}\nActual:\n{other.Hits}\n{Tree}"
                : !Pixels.AsSpan().SequenceEqual(other.Pixels) ? $"The pictures differ {GetDifference(other)}.\n{Tree}"
                : null;

        /// <summary>Says where and how much.</summary>
        private string GetDifference(Seen other)
        {
            var (left, top, right, bottom, most) = (int.MaxValue, int.MaxValue, 0, 0, 0);
            for (var i = 0; i < Pixels.Length; i++)
            {
                if (Pixels[i] != other.Pixels[i])
                {
                    var (x, y) = (i / BytesPerPixel % Width, i / BytesPerPixel / Width);
                    (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
                    most = Math.Max(most, Math.Abs(Pixels[i] - other.Pixels[i]));
                }
            }

            return $"by {most} of 255 at most, from {left}, {top} to {right}, {bottom}";
        }

        private static string GetPath(Visual visual, int number)
        {
            if (number == 0)
            {
                return "-";
            }

            if (visual.Number == number)
            {
                return "*";
            }

            var children = visual.UntrackedChildren;
            for (var i = 0; i < children.Length; i++)
            {
                if (GetPath(children[i], number) is not "-" and var path)
                {
                    return $"{i}{path}";
                }
            }

            return "-";
        }
    }
}
