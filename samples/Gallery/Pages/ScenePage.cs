// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using Gallery.Looks;
using Gallery.Shell;
using Studio;
using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Metal;
using XenoAtom.UI.Rendering;

namespace Gallery.Pages;

/// <summary>A small 3D editor. The engine in <c>samples/Studio</c> draws the objects, and all that is over and beside them are controls of the library.</summary>
internal static class ScenePage
{
    private const double Height = 500;

    private static readonly Color[] s_colors =
    [
        Color.FromSrgb(0xE8, 0x8B, 0x5A), Color.FromSrgb(0xEE, 0x5D, 0x6C), Color.FromSrgb(0xF2, 0xB2, 0x2E), Color.FromSrgb(0x0E, 0x9C, 0x93), Color.FromSrgb(0x6C, 0x5C, 0xE0), Color.FromSrgb(0xD8, 0xDC, 0xE2),
    ];

    public static Visual Create()
    {
        var model = new StudioModel();
        return new VStack(
            CreateStudio(model, Height, MetalGraphics.IsSupported ? [new MetalStudio(model.Report), new VulkanStudio(model.Report)] : [new VulkanStudio(model.Report)]),
            PageView.Section("Your engine", "A view takes one or more of these, and uses the first that fits the window. All have the same state, so the app does not change.", PageView.Table(
                ("VulkanSceneEngine", new TextBlock("For Windows, Linux and older Macs. It draws with XenoAtom.Graphics into the frame of the window.") { Color = ThemeColor.InkSoft }),
                ("MetalSceneEngine", new TextBlock("For a Mac with Apple silicon. It calls Metal directly, through Pomme.") { Color = ThemeColor.InkSoft }),
                ("BitmapSceneEngine", new TextBlock("For each computer. It writes pixels into memory, such as the frames of a video or the picture of an emulator.") { Color = ThemeColor.InkSoft }))))
        {
            Spacing = PageView.Distance,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
    }

    /// <summary>Creates the editor: the scene, and the controls over, beside and below it.</summary>
    /// <param name="model">What it changes.</param>
    /// <param name="height">The height of the scene.</param>
    /// <param name="engines">What can draw the scene.</param>
    public static Visual CreateStudio(StudioModel model, double height, params ReadOnlySpan<SceneEngine<StudioState>> engines)
        => new Beside(new VStack(CreateStage(model, CreateView(model, engines), height), CreateNumbers(model)) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch }, CreateInspector(model))
        {
            ColumnWidth = 280,
            SecondWidth = 300,
            Spacing = 16,
        };

    private static SceneView<StudioState> CreateView(StudioModel model, ReadOnlySpan<SceneEngine<StudioState>> engines)
    {
        var view = new SceneView<StudioState>(() => model.State, engines)
        {
            Name = "Studio",
            CornerRadius = 12,
        };
        view.Bind.IsRunning.BindTo(model.IsRunning);
        view.Description(() => model.Selected is { } item ? $"{model.Items.Length} objects on a floor. {item.Name} is selected." : $"{model.Items.Length} objects on a floor.");

        var (last, isPressed, isMoved) = (default(PointF64), false, false);
        view.PointerPressed += (_, ref e) =>
        {
            (last, isPressed, isMoved) = (e.GetPosition(view), true, false);
            view.Focus();
            e.IsHandled = true;
        };
        view.PointerMoved += (_, ref e) =>
        {
            // A press that the system takes away has no release.
            isPressed &= e.HeldButtons != PointerButtons.None;
            if (!isPressed || (!isMoved && !e.IsDragging))
            {
                return;
            }

            var (next, size) = (e.GetPosition(view), view.Size);
            var (x, y) = ((next.X - last.X) / size.Height, (next.Y - last.Y) / size.Height);
            (last, isMoved) = (next, true);
            var camera = model.Camera.Peek();
            model.Hold(e.HeldButtons == PointerButtons.Left && e.Modifiers == KeyModifiers.None ? camera.Orbit(-x * 4, y * 4) : camera.Pan(x, y));
        };
        view.PointerReleased += (_, ref e) =>
        {
            if (isPressed && !isMoved && e.Button == PointerButton.Left)
            {
                var (place, size) = (e.GetPosition(view), view.Size);
                var found = model.State.Find(size.Width / size.Height, place.X / size.Width, place.Y / size.Height);
                model.Select(found);
            }

            isPressed = false;
        };
        view.PointerScrolled += (_, ref e) =>
        {
            // The page scrolls with the wheel too, so the scene only takes it when somebody works with it.
            if (view.IsFocused && e.Scroll.Y != 0)
            {
                model.Hold(model.Camera.Peek().Zoom(Math.Exp(-e.Scroll.Y * .002)));
                e.IsHandled = true;
            }
        };
        view.KeyDown += (_, ref e) =>
        {
            var camera = model.Camera.Peek();
            StudioCamera? next = e.Key switch
            {
                Key.Left => camera.Orbit(-.12, 0),
                Key.Right => camera.Orbit(.12, 0),
                Key.Up => camera.Orbit(0, .08),
                Key.Down => camera.Orbit(0, -.08),
                Key.Plus or Key.Equal => camera.Zoom(.9),
                Key.Minus => camera.Zoom(1 / .9),
                _ => null,
            };
            if (next is { } moved && e.Modifiers is KeyModifiers.None or KeyModifiers.Shift)
            {
                model.Hold(moved);
                e.IsHandled = true;
            }
        };
        return view;
    }

    /// <summary>Puts controls over the scene. They are drawn by the same window, so they can be clear as glass, and move with what the engine draws.</summary>
    private static ZStack CreateStage(StudioModel model, SceneView<StudioState> view, double height)
    {
        var run = new Command("", () => model.IsRunning.Value = !model.IsRunning.Value);
        run.Bind.Text.BindTo(new Computed<string>(() => model.IsRunning.Value ? "Stop the objects" : "Turn the objects"));
        run.Bind.Icon.BindTo(new Computed<IconData?>(() => model.IsRunning.Value ? Icons.Pause : Icons.Play));
        var tools = new ToolBar(
            [run],
            [
                new Command("Lines on the floor", () => model.HasGrid.Value = !model.HasGrid.Value) { Icon = Icons.Grid, CheckedWhen = () => model.HasGrid.Value },
                new Command("Shadows", () => model.HasShadows.Value = !model.HasShadows.Value) { Icon = Icons.Sun, CheckedWhen = () => model.HasShadows.Value },
            ],
            [
                new Command("From the front", () => model.Glide(StudioState.Start with { Yaw = 0, Pitch = .12 })) { Icon = Icons.Eye },
                new Command("From above", () => model.Glide(StudioState.Start with { Yaw = 0, Pitch = 1.5, Distance = 10 })) { Icon = Icons.Layers },
                new Command("The first view again", () => model.Glide(StudioState.Start)) { Icon = Icons.Home },
            ]);
        var marks = new Canvas { IsHitTestVisible = false, Ground = context => DrawMarks(context, model) };
        return new ZStack(
            view,
            new ZStack(
                marks.HorizontalAlignment(HorizontalAlignment.Stretch).VerticalAlignment(VerticalAlignment.Stretch),
                new Plate(tools) { Padding = new InsetsF64(5), Margin = new InsetsF64(12), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom }.Use(GlassPlate.Default),
                new Plate(new HStack(new Icon(Icons.Chip).Color(ThemeColor.Signal), new TextBlock { Kind = TextKind.Caption }.Text(() => model.Measured.Value?.Device ?? "")) { Spacing = 6 })
                {
                    Padding = new InsetsF64(10, 5),
                    Margin = new InsetsF64(12),
                    HorizontalAlignment = HorizontalAlignment.Start,
                    VerticalAlignment = VerticalAlignment.Top,
                }.Use(GlassPlate.Default).IsVisible(() => model.Measured.Value is not null))
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
            }.IsVisible(() => view.Status == SceneStatus.Shown))
        {
            Height = height,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
    }

    /// <summary>Draws the name at the selected object, and the directions of the scene.</summary>
    private static void DrawMarks(CanvasContext context, StudioModel model)
    {
        var (bounds, state) = (context.Bounds, model.State);
        if (bounds is not { Width: > 0, Height: > 0 })
        {
            return;
        }

        if (model.Selected is { } item && state.Project(item.Value.Center + new Vector3(0, item.Value.Radius, 0), bounds.Width / bounds.Height) is { } top)
        {
            var place = RectF64.FromSize((top.X * bounds.Width) - 52, (top.Y * bounds.Height) - 34, 104, 24);
            context.Fill(place, 12, ThemeColor.Accent);
            context.Text(item.Name, place.Deflate(new InsetsF64(8, 3)), TextKind.Caption, ThemeColor.OnAccent, TextAlign.Center);
        }

        // Each direction as the camera sees it. What points to the front is drawn last.
        var center = new PointF64(bounds.Width - 48, 48);
        var back = Matrix4x4.CreateLookAt(state.Camera.Eye - state.Camera.Target, Vector3.Zero, Vector3.UnitY);
        Span<(string Name, Vector3 Way, ThemeColor Color)> ways =
        [
            ("X", Vector3.TransformNormal(Vector3.UnitX, back), ThemeColor.Chart5),
            ("Y", Vector3.TransformNormal(Vector3.UnitY, back), ThemeColor.Chart3),
            ("Z", Vector3.TransformNormal(Vector3.UnitZ, back), ThemeColor.Chart1),
        ];
        ways.Sort(static (a, b) => a.Way.Z.CompareTo(b.Way.Z));
        foreach (var (name, way, color) in ways)
        {
            var end = new PointF64(center.X + (way.X * 26), center.Y - (way.Y * 26));
            context.Line(center, end, 2, color);
            context.Fill(RectF64.FromSize(end.X - 8, end.Y - 8, 16, 16), 8, color);
            context.Text(name, RectF64.FromSize(end.X - 8, end.Y - 8, 16, 16), TextKind.Caption, ThemeColor.Plate, TextAlign.Center);
        }
    }

    private static Plate CreateInspector(StudioModel model)
    {
        var list = new ListView<StudioItem, string>(new BindableList<StudioItem>(model.Items), static item => item.Name)
        {
            ItemContent = static (item, _) => new HStack(
                new Canvas { Width = 14, Height = 14, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Ground = context => context.Fill(context.Bounds, 7, item.Value.Color.Value) },
                new TextBlock(() => item.Value.Name)) { Spacing = 10 },
            Name = "Objects",
            ItemText = static item => item.Name,
            SelectionMode = SelectionMode.One,
            Selection = model.Selection,
            RowHeight = 30,
            Height = (30 * model.Items.Length) + 8,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        return new Plate(new VStack(
            new HStack(new Icon(Icons.Box).Color(ThemeColor.Chart2), new TextBlock("Objects").Kind(TextKind.LabelStrong)) { Spacing = 8 },
            list,
            new Rule(),
            new ComputedVisual(() => model.Selected is { } item ? CreateEditor(item) : new TextBlock("Click an object in the scene to change it.") { Color = ThemeColor.InkSoft, Margin = new InsetsF64(0, 8) }),
            new Rule(),
            CreateRow("Light from", new Slider(model.Light) { Minimum = -180, Maximum = 180, Step = 1, DefaultValue = -55 }, () => $"{model.Light.Value:0}°"))
        {
            Spacing = 12,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        })
        {
            Padding = new InsetsF64(14, 12),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        }.Use(FramePlate.Default);
    }

    private static VStack CreateEditor(StudioItem item)
    {
        var colors = new HStack { Spacing = 0 };
        foreach (var color in s_colors)
        {
            colors.Add(new Button { Name = color.ToString() }.Use(new SwatchButton(color)).IsChecked(() => item.Color.Value == color).Click(() => item.Color.Value = color));
        }

        return new VStack(
            new EdgeLayout()
                .Right(new ColorPicker(item.Color) { Name = "Another color" })
                .Center(colors.HorizontalAlignment(HorizontalAlignment.Start).VerticalAlignment(VerticalAlignment.Center)).HorizontalAlignment(HorizontalAlignment.Stretch),
            CreateRow("Size", new Slider(item.Size) { Minimum = .4, Maximum = 2.8, DefaultValue = item.Size.Peek() }, () => $"{item.Size.Value:0.00} m"),
            CreateRow("Turn", new Slider(item.Turn) { Minimum = -180, Maximum = 180, Step = 1, DefaultValue = 0 }, () => $"{item.Turn.Value:0}°"),
            CreateRow("Roughness", new Slider(item.Roughness) { DefaultValue = item.Roughness.Peek() }, () => $"{item.Roughness.Value:P0}"),
            CreateRow("Metal", new Slider(item.Metal) { DefaultValue = item.Metal.Peek() }, () => $"{item.Metal.Value:P0}"))
        {
            Spacing = 12,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
    }

    private static VStack CreateRow(string name, Slider slider, Func<string> text)
    {
        slider.Format = _ => text();
        return new VStack(
            new EdgeLayout()
                .Right(new TextBlock(() => text()).Kind(TextKind.Numeric))
                .Center(new TextBlock(name).Color(ThemeColor.InkSoft)).HorizontalAlignment(HorizontalAlignment.Stretch),
            slider.Name(name).HorizontalAlignment(HorizontalAlignment.Stretch)) { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    /// <summary>Creates the numbers that the engine has measured.</summary>
    private static Visual CreateNumbers(StudioModel model)
    {
        return new WrapStack(
            Number(Icons.Gauge, ThemeColor.Chart1, "Images in a second", static (model, _) => model.IsRunning.Value, static report => report.ImagesPerSecond > 0 ? $"{report.ImagesPerSecond:0}" : "Starts", "Only after a change"),
            Number(Icons.Clock, ThemeColor.Chart6, "Work of the window for each", null, static report => $"{report.Milliseconds:0.00} ms", ""),
            Number(Icons.Layers, ThemeColor.Chart2, "Triangles", null, static report => $"{report.Triangles:N0}", ""),
            Number(Icons.Image, ThemeColor.Chart3, "Image", null, static report => $"{report.Size.Width} × {report.Size.Height}, {report.Samples} samples", "")) { Spacing = 28, LineSpacing = 10 }.IsVisible(() => model.Measured.Value is not null);

        HStack Number(IconData icon, ThemeColor color, string name, Func<StudioModel, StudioReport, bool>? isLive, Func<StudioReport, string> text, string otherwise) => new(
            new Icon(icon).Color(color),
            new VStack(
                new TextBlock { Kind = TextKind.Numeric }.Text(() => model.Measured.Value is not { } report ? "" : isLive?.Invoke(model, report) == false ? otherwise : text(report)),
                new TextBlock(name).Kind(TextKind.Caption).Color(ThemeColor.InkSoft))) { Spacing = 8 };
    }
}

/// <summary>What the page knows. The state of the scene is made of it, and is made again when something changes that it has read.</summary>
internal sealed class StudioModel
{
    private const double GlideTime = .45;

    private readonly Computed<ImmutableArray<StudioObject>> _objects;
    private readonly State<(StudioCamera From, double Start)?> _glide = new(null);

    public StudioModel()
    {
        Items = [.. StudioState.Items.Select(static item => new StudioItem(item))];

        // The camera moves often, and the objects stay the same meanwhile.
        _objects = new(() => [.. Items.Select(static item => item.Value)]);
        Select(0);
    }

    public ImmutableArray<StudioItem> Items { get; }

    /// <summary>Gets what the list has selected, which the scene shows too.</summary>
    public ItemSelection<string> Selection { get; } = new();

    public StudioItem? Selected => Items.FirstOrDefault(item => Selection.Contains(item.Name));

    /// <summary>Gets where the camera is, or to where it glides.</summary>
    public State<StudioCamera> Camera { get; } = new(StudioState.Start);

    public State<double> Light { get; } = new(-55);

    public State<bool> IsRunning { get; } = new(false);

    public State<bool> HasGrid { get; } = new(true);

    public State<bool> HasShadows { get; } = new(true);

    public State<StudioReport?> Measured { get; } = new(null);

    public StudioState State
    {
        get
        {
            var theme = Application.Current.Theme;
            return new(_objects.Value, Selected is { } item ? Items.IndexOf(item) : -1, GetCamera(), Light.Value, HasGrid.Value, HasShadows.Value, theme[ThemeColor.Well], theme[ThemeColor.Accent]);
        }
    }

    public void Select(int index)
    {
        if (index < 0)
        {
            Selection.Clear();
        }
        else
        {
            Selection.Set(Items[index].Name);
        }
    }

    public void Report(StudioReport report) => Measured.Value = report;

    /// <summary>Moves the camera with the hand, so at once.</summary>
    public void Hold(StudioCamera camera) => (_glide.Value, Camera.Value) = (null, camera);

    /// <summary>Moves the camera after a press on a button, so it takes its time.</summary>
    public void Glide(StudioCamera camera)
    {
        if (Application.Current.HasReducedMotion)
        {
            Hold(camera);
            return;
        }

        var glide = (GetCamera(), Clock.Seconds);
        (_glide.Value, Camera.Value) = (glide, camera);
        _ = EndAsync(Application.Current.TimeProvider);

        // Who reads the clock runs in each frame, so it has to end.
        async Task EndAsync(TimeProvider time)
        {
            await Task.Delay(TimeSpan.FromSeconds(GlideTime), time);
            if (_glide.Peek() == glide)
            {
                _glide.Value = null;
            }
        }
    }

    private StudioCamera GetCamera()
    {
        if (_glide.Value is not { } glide)
        {
            return Camera.Value;
        }

        // While it reads the clock it runs again in each frame.
        var time = (Clock.Seconds - glide.Start) / GlideTime;
        return time is < 0 or >= 1 ? Camera.Value : glide.From.MoveTo(Camera.Value, 1 - Math.Pow(1 - time, 3));
    }
}

/// <summary>An object that the controls change.</summary>
internal sealed class StudioItem(StudioObject start)
{
    public string Name => start.Name;

    public State<Color> Color { get; } = new(start.Color);

    public State<double> Size { get; } = new(start.Size);

    public State<double> Turn { get; } = new(start.Turn);

    public State<double> Roughness { get; } = new(start.Roughness);

    public State<double> Metal { get; } = new(start.Metal);

    public StudioObject Value => start with { Color = Color.Value, Size = Size.Value, Turn = Turn.Value, Roughness = Roughness.Value, Metal = Metal.Value };
}
