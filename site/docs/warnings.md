---
title: Warnings of the compiler
---

# Warnings of the compiler

The package finds common mistakes while you type, and one more when you build. Each warning has a number that starts with `XUI`.

<!-- given:
State<double> volume = new(0);
public sealed partial class Lamp : Control { [Bindable] public partial bool IsOn { get; set; } protected override ControlRenderer GetRenderer(Skin skin) => null!; }
-->

| Warning | What it means |
| :--- | :--- |
| [`XUI001`](#xui001) | The drawing reads a property that does not tell when it changes |
| [`XUI002`](#xui002) | A function that always returns the same value |
| [`XUI003`](#xui003) | The drawing creates objects |
| [`XUI004`](#xui004) | One visual is in two places |
| [`XUI005`](#xui005) | A renderer remembers a control |
| [`XUI006`](#xui006) | An event that nobody around can hear |
| [`XUI100`](#xui100) | A Release build that others can control |

They only report what is certain. So no warning does not mean that there is no mistake.

## XUI001

`OnRender` reads `Level`, but nobody tells it when `Level` changes. The window keeps showing the old value.

<!-- wrong: XUI001 -->
```csharp
public sealed partial class LevelBar : Visual
{
    public double Level { get; set; }

    protected override void OnRender(DrawContext context)
        => context.Fill(new RectF64(0, 0, Level, 4), ThemeColor.Signal);    // wrong
}
```

Make it a bindable property:

```csharp
public sealed partial class LevelBar : Visual
{
    [Bindable]
    public partial double Level { get; set; }           // right

    protected override void OnRender(DrawContext context)
        => context.Fill(new RectF64(0, 0, Level, 4), ThemeColor.Signal);
}
```

## XUI002

A function is only needed for something that changes:

<!-- wrong: XUI002 -->
```csharp
new TextBlock(() => "Volume");                  // wrong
new TextBlock("Volume");                        // right
new TextBlock(() => $"{volume.Value} dB");      // right, it follows the value
```

## XUI003

`OnRender` runs often, up to once per frame. If it creates objects, the garbage collector has to clean up all the time.

<!-- in: sealed class LevelText : Visual -->
<!-- wrong: XUI003 -->
```csharp
private readonly State<int[]> _values = new([1, 2, 3]);

protected override void OnRender(DrawContext context)
{
    var large = _values.Value.Where(static v => v > 1).ToArray();    // wrong
    context.Fill(new RectF64(0, 0, large.Length, 4), ThemeColor.Signal);
}
```

Use a loop, or compute the values when they change and keep the result.

## XUI004

A visual has one place in the tree. The second one throws an exception.

<!-- wrong: XUI004 -->
```csharp
var name = new TextBlock("Name");
new VStack(name, new Plate(name));              // wrong
```

Create two visuals. If they show the same value, both can read the same `State<T>`.

## XUI005

One renderer draws all controls of its type, so a field would hold the wrong one most of the time.

<!-- wrong: XUI005 -->
```csharp
public class LampRenderer : ControlRenderer<Lamp>
{
    private Lamp? _lamp;                        // wrong

    public override void Render(Lamp control, DrawContext context)
        => context.Fill(context.Bounds, 6, control.IsOn ? ThemeColor.Ok : ThemeColor.Rest);
}
```

Use the parameter `control`. For something expensive that belongs to one control, call `Keep`.

## XUI006

The generator writes an event with `[RoutedEvent]`. It can do this only for an event that is `partial` and not `static`, on a visual, with an `EventHandler<T>` whose `T` is a `RoutedEventArgs`:

<!-- wrong: XUI006 -->
```csharp
public sealed partial class Wheel : Visual
{
    [RoutedEvent]
    public event EventHandler<RoutedEventArgs>? Turned;             // wrong

    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Moved;      // right
}
```

## XUI100

A Release build references `XenoAtom.UI.Mcp`. With it, other programs of the same user can control your app. Reference the package [only in Debug](inspector.md).

This one comes from the build of your app and not from the compiler. If your users may control the app, allow it in the project file:

```xml
<AllowMcpEndpointInRelease>true</AllowMcpEndpointInRelease>
```

## Turn one off

For all others, use `.editorconfig`:

```ini
dotnet_diagnostic.XUI002.severity = none
```

With `error` instead of `none`, a warning stops the build. That is a good choice for `XUI001`.

## Next step

A coding agent can check your app too. See [Agents](agents.md).
