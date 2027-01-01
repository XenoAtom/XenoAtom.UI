# A panel of your own

First try `Grid`, `VStack`, `Wrap` and `EdgeLayout`. A panel measures its children, then gives each a rectangle:

```csharp
public sealed partial class TwoColumns : Panel
{
    public TwoColumns(params ReadOnlySpan<Visual> children) : base(children)
    {
    }

    [Bindable]
    public partial double Gap { get; set; } = 12;

    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var column = GetColumn(context.Constraints.MaxWidth);
        double left = 0, right = 0, width = 0;
        foreach (var child in Children)
        {
            var size = context.Measure(child, new LayoutConstraints(column, double.PositiveInfinity)).Natural;
            width = Math.Max(width, size.Width);
            if (left <= right)
            {
                left += size.Height + Gap;
            }
            else
            {
                right += size.Height + Gap;
            }
        }

        return new SizeHints(context.RoundUp(new SizeF64((2 * width) + Gap, Math.Max(0, Math.Max(left, right) - Gap))))
        {
            GrowX = 1,
            ShrinkX = 1,
        };
    }

    protected override void OnArrange(ArrangeContext context)
    {
        var column = context.Round(GetColumn(context.Bounds.Width));
        double left = 0, right = 0;
        foreach (var child in Children)
        {
            var height = context.Measure(child, new LayoutConstraints(column, double.PositiveInfinity)).Natural.Height;
            if (left <= right)
            {
                context.Arrange(child, RectF64.FromSize(0, left, column, height));
                left += height + Gap;
            }
            else
            {
                context.Arrange(child, RectF64.FromSize(column + Gap, right, column, height));
                right += height + Gap;
            }
        }
    }

    private double GetColumn(double width) => Math.Max(0, (width - Gap) / 2);
}
```

- **Constraints can be infinite**, such as the height in a `ScrollViewer`. Never return an infinite size.
- **`SizeHints`** has `Natural`, `Min`, `Max`, and `GrowX`, `ShrinkX` for the share of free or missing space. `Baseline` lines texts up.
- **Measuring again in `OnArrange` is cheap** with the same constraints.
- **Never set a value** in `OnMeasure` or `OnArrange`: the layout would start over again and again.
- **Round** distances with `context.Round`, and compare with `context.Fits(length, room)`.
- **Right to left** is mirrored for you. Count from the start.
- `Children` is a span, read-only: `Children.Length`, no `Add`. What comes and goes is a `ForEach` or an `If`.
- Hidden children (`IsVisible = false`) take no room: skip them with `child.IsVisible`.
- `Padding` of a `Panel` is a property that you have to respect yourself.
