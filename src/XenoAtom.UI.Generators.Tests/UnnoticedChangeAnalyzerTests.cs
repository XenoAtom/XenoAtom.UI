// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Generators.Analyzers;

namespace XenoAtom.UI.Generators.Tests;

[TestClass]
public sealed class UnnoticedChangeAnalyzerTests
{
    [TestMethod]
    [DataRow("private double _gain; public void Set(double gain) => _gain = gain;", "[|_gain|]", DisplayName = "Field")]
    [DataRow("private double _gain; public double Gain { get => _gain; set => _gain = value; }", "[|_gain|]", DisplayName = "Field behind a property")]
    [DataRow("private double _gain; public double Gain { get => _gain; set => _gain = value; }", "[|Gain|]", DisplayName = "Property that gives back a field")]
    [DataRow("private double _gain; public double Gain { get { return _gain; } set { _gain = value; } }", "[|this.Gain|]", DisplayName = "Property with blocks")]
    [DataRow("public double Gain { get; set; }", "[|Gain|]", DisplayName = "Automatic property")]
    [DataRow("public double Gain { get; private set; } public void Set() => Gain = 1;", "[|Gain|]", DisplayName = "Private setter")]
    [DataRow("internal double Gain;", "[|Gain|]", DisplayName = "Field that others write")]
    [DataRow("private double _gain; public Dial() => Clicked += (_, _) => _gain = 1; public event EventHandler? Clicked; public void Click() => Clicked?.Invoke(this, EventArgs.Empty);", "[|_gain|]", DisplayName = "Handler in the constructor")]
    [DataRow("private double _gain, _other; public void Set() => (_gain, _other) = (1, 2);", "[|_gain|]", DisplayName = "Tuple")]
    [DataRow("private double _gain; [Bindable] public partial int Version { get; set; } public void Set() { _gain = 1; Version++; }", "[|_gain|]", DisplayName = "Sign that nobody reads")]
    [DataRow("private double _gain; public void Set() { VerifyAccess(); _gain = 1; }", "[|_gain|] + _gain", DisplayName = "Once for each method")]
    public async Task ValueThatChanges_IsReported(string members, string read)
    {
        await AnalyzerTest.VerifyAsync(new UnnoticedChangeAnalyzer(), Dial(members, read));
    }

    [TestMethod]
    [DataRow("private readonly double _gain = 1;", "_gain", DisplayName = "Readonly field")]
    [DataRow("private const double Gain = 1;", "Gain", DisplayName = "Constant")]
    [DataRow("public static double Gain { get; set; }", "Gain", DisplayName = "Static")]
    [DataRow("public double Gain { get; } = 1;", "Gain", DisplayName = "Property without a setter")]
    [DataRow("public double Gain { get; init; }", "Gain", DisplayName = "Init")]
    [DataRow("private double _gain; public double Gain { get => _gain; init => _gain = value; }", "Gain + _gain", DisplayName = "Init with a field")]
    [DataRow("[Bindable] public partial double Gain { get; set; }", "Gain", DisplayName = "Bindable")]
    [DataRow("[Bindable] public partial double Level { get; set; } public double Gain { get => Level * 2; set => Level = value / 2; }", "Gain", DisplayName = "Computed from a bindable property")]
    [DataRow("private double _gain; public Dial() => _gain = 1;", "_gain", DisplayName = "Only the constructor writes")]
    [DataRow("private double _gain; public Dial() => Build(); private void Build() => _gain = 1;", "_gain", DisplayName = "A part of the constructor writes")]
    [DataRow("private double _gain; protected override void OnAttached() => _gain = 1;", "_gain", DisplayName = "Before the first run")]
    [DataRow("private double _gain; protected override void OnAttached() => Init(); private void Init() => _gain = 1;", "_gain", DisplayName = "A part of what runs before the first run")]
    [DataRow("private State<double> _gain = new(1); public void Set() => _gain = new(2);", "_gain.Value", DisplayName = "State")]
    [DataRow("public Computed<double> Gain { get; set; } = new(() => 1);", "Gain.Value", DisplayName = "Computed")]
    [DataRow("private BindableList<double> _gains = new(); public void Clear() => _gains = new();", "_gains.Count", DisplayName = "List")]
    [DataRow("", "Size.Width + Bounds.Width + Children.Length + Width + (Parent is null ? 0 : 1) + (Window is null ? 0 : 1) + (IsHovered ? 1 : 0)", DisplayName = "Members of the framework")]
    [DataRow("private double _gain; [Bindable] public partial int Version { get; set; } public void Set() { _gain = 1; Version++; }", "Version * _gain", DisplayName = "Sign with a property")]
    [DataRow("private double _gain; private readonly State<int> _version = new(0); public void Set() { _gain = 1; Changed(); } private void Changed() => _version.Value++;", "_version.Value * _gain", DisplayName = "Sign with a state")]
    [DataRow("private Visual? _head; public Visual? Head { get => _head; set { if (_head is not null) RemoveChild(_head); _head = value; if (value is not null) AddChild(value); } }", "Children.Length * (_head is null ? 0 : 1)", DisplayName = "Sign with the children")]
    [DataRow("private double _gain; public void Set() => _gain = 1;", "nameof(_gain).Length", DisplayName = "Name")]
    [DataRow("private double _gain; public void Set() => _gain = 1;", "Width > 0 ? 1 : throw new InvalidOperationException($\"{_gain}\")", DisplayName = "Failure")]
    public async Task ValueThatStaysOrTellsItsChanges_IsNotReported(string members, string read)
    {
        await AnalyzerTest.VerifyAsync(new UnnoticedChangeAnalyzer(), Dial(members, read));
    }

    [TestMethod]
    public async Task Message_NamesBoth()
    {
        var messages = await AnalyzerTest.VerifyAsync(new UnnoticedChangeAnalyzer(), Dial("public double Gain { get; set; }", "[|Gain|]"));
        Assert.AreEqual("'OnRender' reads 'Gain', and does not run again when it changes. Make it a property with [Bindable], or one that cannot change.", messages.Single());
    }

    [TestMethod]
    public async Task Cache_IsNotReported()
    {
        await AnalyzerTest.VerifyAsync(new UnnoticedChangeAnalyzer(), """
            public sealed partial class Dial : Visual
            {
                private double _width;
                private double _last;
                private double[] _stops = new double[4];
                private int _runs;
                public int Measured { get; private set; }

                public void Reset() => (_width, _last, _stops) = (0, 0, new double[8]);

                protected override SizeHints OnMeasure(MeasureContext context)
                {
                    Measured++;
                    if (_last != Width)
                    {
                        (_last, _width) = (Width, Width * 2);
                    }

                    Fill();
                    return new SizeHints(new SizeF64(_width, _stops[0]));
                }

                protected override void OnRender(DrawContext context)
                {
                    _runs++;
                    context.Fill(new RectF64(0, 0, _width, _stops[1]), ThemeColor.Ink);
                }

                private void Fill() => _stops[0] = 1;
            }
            """);
    }

    [TestMethod]
    public async Task AllPhases_AreRead()
    {
        await AnalyzerTest.VerifyAsync(new UnnoticedChangeAnalyzer(), """
            public partial class Dial : Visual
            {
                public double Gain { get; set; }
                protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64([|Gain|], 1));
                protected override void OnArrange(ArrangeContext context) { if ([|Gain|] > 1) { base.OnArrange(context); } }
                protected override void OnRender(DrawContext context) => context.Fill(new RectF64(0, 0, [|Gain|], 1), ThemeColor.Ink);
                protected override void OnFocusLost() => Gain = Gain + 1;
                public double Twice() => Gain * 2;
                protected virtual void OnRender(double context) => Gain = Gain * context;
            }

            public sealed class SmallDial : Dial
            {
                protected override void OnRender(DrawContext context) => context.Fill(new RectF64(0, 0, [|Gain|], 1), ThemeColor.Ink);
            }
            """);
    }

    [TestMethod]
    public async Task CacheOfTheBaseClass_IsNotReported()
    {
        await AnalyzerTest.VerifyAsync(new UnnoticedChangeAnalyzer(), """
            public abstract class Scale : Visual
            {
                protected double Length;
                protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(Length = context.Constraints.MaxWidth, 1));
            }

            public sealed class Ruler : Scale
            {
                protected override void OnRender(DrawContext context) => context.Fill(new RectF64(0, 0, Length, 1), ThemeColor.Ink);
            }
            """);
    }

    [TestMethod]
    public async Task Renderer_ReadsItselfAndTheControl()
    {
        await AnalyzerTest.VerifyAsync(new UnnoticedChangeAnalyzer(), """
            public sealed class Options { public double Radius { get; set; } }

            public sealed partial class Lamp : Control
            {
                [Bindable] public partial bool IsOn { get; set; }
                public bool IsHot { get; private set; }
                public bool IsOld { get; private set; }
                public Options Options { get; } = new();
                public Lamp() => IsOld = true;
                protected override void OnPointerCanceled() => IsHot = true;
                protected override ControlRenderer GetRenderer(Skin skin) => LampRenderer.Default;
            }

            public class LampRenderer : ControlRenderer<Lamp>
            {
                public static LampRenderer Default { get; } = new() { Gap = 2 };
                public double Radius { get; set; } = 6;
                public double Gap { get; init; }

                public override SizeHints Measure(Lamp control, MeasureContext context) => new(new SizeF64([|Radius|], Gap));

                public override void Render(Lamp control, DrawContext context)
                    => context.Fill(context.Bounds, control.Options.Radius, control.IsOn || [|control.IsHot|] || control.IsOld ? ThemeColor.Signal : ThemeColor.Well);
            }
            """);
    }

    private static string Dial(string members, string read) => $$"""
        public sealed partial class Dial : Visual
        {
            {{members}}
            protected override void OnRender(DrawContext context) => context.Fill(new RectF64(0, 0, {{read}}, 1), ThemeColor.Ink);
        }
        """;
}
