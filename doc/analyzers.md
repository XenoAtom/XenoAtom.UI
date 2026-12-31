# Analyzers

<!-- given:
State<double> volume = new(0);
double Scale => 2;
public sealed partial class Lamp : Control { [Bindable] public partial bool IsOn { get; set; } protected override ControlRenderer GetRenderer(Skin skin) => null!; }
-->

The package `XenoAtom.UI` has analyzers, so the compiler and the editor find mistakes that the compiler alone does not know. They report only what is certain: code without a warning can still have the mistake. All of them are warnings. Turn one off in `.editorconfig`:

```ini
dotnet_diagnostic.XUI001.severity = none
```

A *phase* is `OnMeasure`, `OnArrange` and `OnRender` of a visual, and `Measure`, `Arrange`, `Render` and `DrawFocus` of a renderer.

## XUI001

**A phase reads a value that is not bindable.** Nothing tells the phase about a change, so the window shows the old value.

<!-- wrong: XUI001 -->
```csharp
public sealed partial class Meter : Visual
{
    public double Level { get; set; }

    protected override void OnRender(DrawContext context)
        => context.Fill(new RectF64(0, 0, Level, 4), ThemeColor.Signal);    // wrong
}
```

Right is a property that tells its readers: `[Bindable] public partial double Level { get; set; }`.

These are fine: a value that cannot change after the constructor, a `State<T>`, `Computed<T>` or `BindableList<T>`, a cache that the phase itself or the measuring writes, and a field whose writers also change a bindable property that the phase reads.

Not found: a change inside an object, such as an entry of a `List<T>`, a read in another method that the phase calls, or in a lambda, and a setter with code of its own around `field`.

## XUI002

**A function where a value is enough.** A function makes a run that looks for changes. When nothing in it can change, the value alone does the same for less.

<!-- wrong: XUI002 -->
```csharp
new TextBlock(() => "Volume");              // wrong
new TextBlock("Volume");                    // right
new TextBlock(() => $"{volume.Value} dB");  // right: it follows the state
```

Reported are functions with only constants, colors of the theme, readonly fields, and locals and parameters that nothing writes after their declaration. The rule looks at the constructor of `TextBlock` and at the methods for bindable properties.

Not found: a function that calls a method or reads a property, even one that always returns the same, `null`, `new Computed<T>(...)`, and the property `TextBlock.Source`.

## XUI003

**A phase allocates.** Phases run often, also for each frame of an animation, and each object makes the garbage collector work. Found are a lambda with a capture, LINQ that makes a sequence, and a new string.

<!-- in: sealed class Knob : Visual -->
<!-- wrong: XUI003 -->
```csharp
protected override void OnRender(DrawContext context)
{
    var scale = Scale;
    var a = context.Style((ButtonStyle style) => style.Radius * scale);      // wrong
    var b = context.Style(static (ButtonStyle style) => style.Radius) * scale; // right
}
```

These are fine: what is in a `throw` or a `catch`, and what is behind the test of a cache, such as `if (_text is null)` in a method that also writes `_text`. A string for a [`TextBlock`](getting-started.md) belongs into its function, `new TextBlock(() => $"{count.Value}")`, which allocates nothing.

Not found: `new`, boxing, a method as a delegate, LINQ that returns a value, `ToString()` of a whole number, and an allocation in another method that the phase calls.

## XUI004

**A visual is used in two places.** A visual has only one place in the tree, so the second one throws an `InvalidOperationException`.

<!-- wrong: XUI004 -->
```csharp
var name = new TextBlock("Name");
new VStack(name, new Plate(name));                         // wrong
new VStack(new TextBlock("Name"), new Plate(new TextBlock("Name")));  // right
```

The rule follows a local variable through one block of a method, and only through the visuals and panels of the framework. It says nothing when the visual could have been removed in between.

Not found: a field or a parameter, a place in an `if`, a loop or a function, and a visual that goes into a control of your own or through a method of your own.

## XUI005

**A renderer keeps a control.** One renderer draws all controls of a type, so the field has the wrong one most of the time. It also keeps the control in memory.

<!-- wrong: XUI005 -->
```csharp
public class LampRenderer : ControlRenderer<Lamp>
{
    private Lamp? _lamp;                                             // wrong

    public override void Render(Lamp control, DrawContext context)   // right: use this one
        => context.Fill(context.Bounds, 6, control.IsOn ? ThemeColor.Signal : ThemeColor.Well);
}
```

This includes arrays and collections with visuals, and automatic properties. When a renderer has to remember something for each control, use a `ConditionalWeakTable<TKey, TValue>`.

Not found: a control in an object of another class, in a function with a capture, in a field of the type `object`, or in the parameter of a primary constructor.

## XUI006

**An event does not go through the tree.** It has `[RoutedEvent]`, but the generator writes nothing for it, so only its own visual could tell it and nobody around hears of it.

<!-- wrong: XUI006 -->
```csharp
public sealed partial class Dial : Visual
{
    [RoutedEvent] public event EventHandler<RoutedEventArgs>? Turned;          // wrong
    [RoutedEvent] public partial event EventHandler<RoutedEventArgs>? Moved;   // right
}
```

The class has to be a visual, and the type `EventHandler<T>` with a [`RoutedEventArgs`](input.md#events-of-your-own).

## XUI100

**A Release build has the package `XenoAtom.UI.Mcp`.** Who can use its endpoint can click everything in the app. This warning comes from the build and not from an analyzer, see [Agents](agents.md#in-the-app). Reference the package only in Debug, or set `AllowMcpEndpointInRelease` to `true` in the project.
