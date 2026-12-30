// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>
/// The application goes on while the window thread still draws, scrolls and moves, so both work at the same time. When they rest, the window has to show what
/// a new application shows. With one thread the same actions tell whether a failure has to do with the threads at all.
/// </summary>
/// <remarks>
/// Two of three frames are drawn while the application works. A fault depends on the moment, so one that is found here needs a test of its own that shows it
/// each time. The variable <c>XAUI_RANDOM</c> sets the number of actions for a long run, as for <see cref="RandomTests"/>.
/// </remarks>
[TestClass]
public sealed class RestlessTests
{
    // Many short lives: each starts with another tree.
    private const int LivesPerSeed = 10;
    private const int ActionsPerLife = 100;

    public static IEnumerable<object[]> Seeds
    {
        get
        {
            var (actions, first) = RandomTests.Settings;

            // A life costs more here than in the other tests, so it is a fifth of the actions.
            var count = Math.Max(1, actions / (LivesPerSeed * ActionsPerLife * 5));
            return Enumerable.Range(first * 1000, count).SelectMany(static seed => new[] { new object[] { seed, false }, new object[] { seed, true } });
        }
    }

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void LayoutAndLayers(int seed, bool hasTwoThreads)
    {
        for (var life = 0; life < LivesPerSeed; life++)
        {
            var random = new Random(unchecked((seed * 1_000_003) + life));
            var world = new RandomWorld { Scale = 1 };
            for (var i = 0; i < 40; i++)
            {
                world.Apply(Next(), null);
            }

            // Every second life has popups that are windows of their own.
            var hasPopups = life % 2 == 1;
            RandomWorld copy;
            byte[] pixels = [];
            SeenPopups? popups = null;
            using (var app = Create(world, hasTwoThreads ? TestThreads.Two : TestThreads.One, hasPopups))
            {
                world.OpenLayers();
                app.Turn();
                app.IsRestless = true;
                for (var i = 0; i < ActionsPerLife; i++)
                {
                    var action = Next();

                    // Another size or scale would wait for the window thread.
                    world.Apply(action.Kind % 16 is 14 or 5 ? action with { Kind = 1 } : action, app);
                    app.Turn();
                    var window = app.Platform.Windows[0];
                    var position = new PointF64(random.Next(300), random.Next(300));
                    app.Platform.Send(window, random.Next(4) switch
                    {
                        0 => new InputEvent { Kind = InputEventKind.PointerPressed, Position = position, Button = PointerButton.Left },
                        1 => new InputEvent { Kind = InputEventKind.PointerReleased, Position = position, Button = PointerButton.Left },
                        2 => new InputEvent { Kind = InputEventKind.PointerScrolled, Position = position, Scroll = new ScrollDelta(0, 1) { Source = ScrollSource.Wheel } },
                        _ => new InputEvent { Kind = InputEventKind.PointerMoved, Position = position },
                    });
                    app.Turn();
                    if (random.Next(5) == 0)
                    {
                        app.Advance(TimeSpan.FromMilliseconds(random.Next(60)));
                    }
                }

                app.IsRestless = false;
                app.Platform.Send(app.Platform.Windows[0], new InputEvent { Kind = InputEventKind.PointerReleased, Button = PointerButton.Left });
                app.LeavePointer();
                app.Window.SetFocus(null);
                app.Turn();
                app.FinishMotion();
                copy = world.Copy();
                if (hasPopups)
                {
                    SeenPopups.Verify(app);
                    popups = SeenPopups.Create(app, world);
                }
                else
                {
                    pixels = app.Capture().Pixels.ToArray();
                }
            }

            using (var app = Create(copy, TestThreads.One, hasPopups))
            {
                copy.OpenLayers();
                app.Turn();
                var message = popups is null
                    ? app.Capture().Pixels.SequenceEqual(pixels) ? null : "The pictures differ."
                    : SeenPopups.Create(app, copy).Compare(popups);
                Assert.IsNull(message, $"seed {seed} life {life}");
            }

            RandomAction Next() => RandomAction.Next(random);
        }
    }

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void MotionAndScrolling(int seed, bool hasTwoThreads)
    {
        for (var life = 0; life < LivesPerSeed; life++)
        {
            var random = new Random(unchecked((seed * 1_000_003) + life + 77));
            var model = new Model();
            var log = new StringBuilder();
            byte[] pixels, rendered;
            PointF64 offset;
            using (var app = new TestApplication(model.CreateWindow, new TestOptions { Threads = hasTwoThreads ? TestThreads.Two : TestThreads.One, Presenting = Dawdle }))
            {
                app.IsRestless = true;
                for (var i = 0; i < ActionsPerLife; i++)
                {
                    var value = random.Next(1 << 20);
                    var position = new PointF64(random.Next(200), random.Next(200));
                    var action = random.Next(12);
                    log.Append(CultureInfo.InvariantCulture, $"{action} {value % 100} {position}\n");
                    switch (action)
                    {
                        case 0:
                            model.IsOpen.Value = !model.IsOpen.Value;
                            break;
                        case 1:
                            model.Rows.Insert(value % (model.Rows.Count + 1), model.Next++);
                            break;
                        case 2 when model.Rows.Count > 4:
                            model.Rows.RemoveAt(value % model.Rows.Count);
                            break;
                        case 3:
                            model.Rows.Move(value % model.Rows.Count, value / 100 % model.Rows.Count);
                            break;
                        case 4:
                            model.Viewer.ScrollTo(new PointF64(0, value % 600), value % 3 == 0 ? Motion.None : Motion.Eighth);
                            break;
                        case 5:
                            model.Width.Value = 20 + (value % 100);
                            break;
                        case 6 or 7:
                            Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = position, Scroll = new ScrollDelta(0, (value % 7) - 3) { Source = value % 2 == 0 ? ScrollSource.Wheel : ScrollSource.Fingers } });
                            break;
                        case 8:
                            Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = position, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
                            break;
                        case 9:
                            Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = position, Button = PointerButton.Left });
                            break;
                        case 10:
                            Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = position });
                            break;
                        default:
                            app.Advance(TimeSpan.FromMilliseconds(value % 90));
                            break;
                    }

                    if (value % 3 != 0)
                    {
                        app.Turn();
                    }
                }

                app.IsRestless = false;
                Send(new InputEvent { Kind = InputEventKind.PointerReleased, Button = PointerButton.Left });
                app.LeavePointer();
                app.Window.SetFocus(null);
                app.Turn();
                app.FinishMotion();
                app.Advance(TimeSpan.FromSeconds(3));
                offset = model.Viewer.Offset;
                pixels = app.Capture().Pixels.ToArray();
                rendered = app.Inspector.Render(new PictureRequest()).Bitmap!.Pixels.ToArray();

                void Send(InputEvent input) => app.Platform.Send(app.Platform.Windows[0], input with { Time = ApplicationInfo.GetTime(app.Application.TimeProvider) });
            }

            Assert.IsTrue(pixels.AsSpan().SequenceEqual(rendered), $"seed {seed} life {life}: the window shows something else than the app means, at {offset}\n{log}");
            var copy = new Model { Next = model.Next };
            copy.IsOpen.Value = model.IsOpen.Value;
            copy.Width.Value = model.Width.Value;
            copy.Rows.Clear();
            copy.Rows.AddRange(model.Rows);
            using (var app = new TestApplication(copy.CreateWindow, new TestOptions { Threads = TestThreads.One }))
            {
                copy.Viewer.Offset = offset;
                app.Turn();
                app.FinishMotion();
                app.Advance(TimeSpan.FromSeconds(3));
                Assert.AreEqual(offset, copy.Viewer.Offset);
                Assert.IsTrue(app.Capture().Pixels.SequenceEqual(pixels), $"seed {seed} life {life}: another picture than in a new window at {offset}\n{log}");
            }
        }
    }

    /// <summary>Makes some frames slow, so that they last while the application goes on.</summary>
    private static void Dawdle() => Thread.SpinWait(Random.Shared.Next(3) == 0 ? Random.Shared.Next(20000) : 0);

    private static TestApplication Create(RandomWorld world, TestThreads threads, bool hasPopups)
        => new(world.CreateWindow, new TestOptions { Scale = world.Scale, Threads = threads, Presenting = Dawdle, Features = new TestOptions().Features & ~(hasPopups ? PlatformFeatures.None : PlatformFeatures.Popups) });

    /// <summary>Rows that come, go and change their places in something that scrolls, below a part that opens.</summary>
    private sealed class Model
    {
        public State<bool> IsOpen { get; } = new(false);

        public State<double> Width { get; } = new(50);

        public BindableList<int> Rows { get; } = [.. Enumerable.Range(0, 30)];

        public int Next { get; set; } = 30;

        public ScrollViewer Viewer { get; private set; } = null!;

        public Window CreateWindow() => new("Test")
        {
            Width = 200,
            Height = 200,
            Content = new VStack(
                new If(() => IsOpen.Value, static () => new Plate(new Button("Open"))).Transition(Transition.Fade.And(Transition.Slide(0, -10)), Motion.Eighth),
                Viewer = new ScrollViewer(new VStack(
                    new Probe(20, 12).Width(() => Width.Value),
                    new ForEach<int, int>(Rows, static row => row, static row => new Button($"Row {row.Value}").Animate(Motion.Sixteenth)).Transition(Transition.Fade, Motion.Eighth))) { Height = 120 }),
        };
    }
}
