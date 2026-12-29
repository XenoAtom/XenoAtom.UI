# Analyzers

The package `XenoAtom.UI` has analyzers, so the compiler and the editor find mistakes that the compiler alone does not know. They report only what is certain: code without a warning can still have the mistake. All of them are warnings. Turn one off in `.editorconfig`:

```ini
dotnet_diagnostic.XUI001.severity = none
```

A *phase* is `OnMeasure`, `OnArrange` and `OnRender` of a visual, and `Measure`, `Arrange`, `Render` and `RenderFocus` of a renderer.

## XUI001

**A phase reads a value that is not bindable.** Nothing tells the phase about a change, so the window shows the old value.

```csharp
public sealed partial class Meter : Visual
{
    public double Level { get; set; }                       // wrong
    [Bindable] public partial double Level { get; set; }    // right

    protected override void OnRender(DrawContext context)
        => context.Fill(new RectF64(0, 0, Level, 4), ThemeColor.Signal);
}
```

These are fine: a value that cannot change after the constructor, a `State<T>`, `Computed<T>` or `BindableList<T>`, a cache that the phase itself or the measuring writes, and a field whose writers also change a bindable property that the phase reads.

Not found: a change inside an object, such as an entry of a `List<T>`, a read in another method that the phase calls, or in a lambda, and a setter with code of its own around `field`.
