# Drawing

`OnRender(DrawContext context)` of a `Visual`, or `Render(control, context)` of a renderer. Units, not pixels. (0, 0) is the left top of the visual, `context.Bounds` its size.

| Call | Draws |
| :--- | :--- |
| `Fill(rect, color)`, `Fill(rect, radius, color)` | A rectangle. A circle has the radius of half its width |
| `Outline(rect, radius, width, color)` | A line inside the rectangle |
| `Surface(rect, radius, color, Relief.Key)` | A ground with its light and edge: `Plate`, `Key`, `Well`, `Float`, `Selection`… It is right in high contrast too |
| `Text(text, rect, TextKind.Body, color)`, `(…, TextAlign.End)` | From the top of `rect` on, as many lines as fit in its height, cut with `…`. It is not centered vertically: `rect.Top + (rect.Height - context.MeasureText(text, kind).Height) / 2` is the top for that. Takes a span, and returns the height |
| `Icon(Icons.Star, rect, color)` | An icon |
| `FocusRing(rect, radius)` | The ring of the keyboard |
| `Shadow(rect, radius, context.Theme.FloatShadow)` | Only below what floats |
| `using (context.Clipping(rect))`, `ClippingRound(rect, radius)` | Cuts off what is drawn in it |
| `Draw(child)` | A child, when you override `OnRender` of a panel |
| `MeasureText(text, kind)` | The size of a text |

Colors are `ThemeColor` roles. `context.GetColor(role)` gives the `Color` for the recorder below.

## Lines, paths, gradients, images

`context.Recorder` is a `PictureRecorder` of XenoAtom.Drawing. Always give it `context.Transform`:

```csharp
sealed partial class Curve : Visual
{
    private readonly PathBuilder _path = new();

    [Bindable]
    public partial IReadOnlyList<double> Values { get; set; } = [];       // 0 to 1. Replace it, do not change it

    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(200, 60)) { GrowX = 1 };

    protected override void OnRender(DrawContext context)
    {
        var (values, bounds) = (Values, context.Bounds);
        if (values.Count < 2)
        {
            return;
        }

        _path.Clear();
        for (var i = 0; i < values.Count; i++)
        {
            var point = new PointF64(bounds.Width * i / (values.Count - 1), bounds.Height * (1 - values[i]));
            if (i == 0)
            {
                _path.MoveTo(point);
            }
            else
            {
                _path.LineTo(point);
            }
        }

        context.Recorder.Stroke(_path, new Stroke(2), context.GetColor(ThemeColor.Chart1), context.Transform);
    }
}
```

The recorder has far more: gradients, dashes, clips by a path, images, layers with opacity, shadows, blur, SVG, rich text. It is the library XenoAtom.Drawing, with skills of its own. They come only with packages that the project references directly, so add `XenoAtom.Drawing`, `XenoAtom.Drawing.Text` or `XenoAtom.Drawing.Svg` in the version that `XenoAtom.UI` uses, and install the skills again:

| Skill | For |
| :--- | :--- |
| `xenoatom-drawing` | Paths, strokes, gradients, colors, matrices, clips |
| `xenoatom-drawing-effects` | Groups with opacity, blend modes, masks, blur, filters |
| `xenoatom-drawing-images` | Images, patterns, pixels |
| `xenoatom-drawing-text` | Text on a path, outlines, mixed styles |
| `xenoatom-drawing-svg` | SVG files |
| `xenoatom-drawing-performance` | What costs much, and why |

In a visual three things differ from their examples: you never make, clear or render the recorder, `context.Transform` is the last argument of each call, and colors come from `context.GetColor(role)`.

## Sharp and right

- **In high contrast `Plate`, `Well` and the ground of the window are black.** A `Fill` with them cannot be seen there: use `Surface`, which draws a line then, or an `Outline`.
- A line of 1 unit as a `Fill` of a thin rectangle is sharp. `context.RoundUp` and `context.Round` in `OnMeasure` and `OnArrange` keep edges on whole pixels at 125 %.
- Sizes come from `context.Sizes`: `Control`, `Row`, `Icon`, `SmallIcon`, `ControlRadius`, `TextScale`.
- From right to left you mirror what you draw yourself: `IsRightToLeft`.
- Nothing is cut at the bounds of a visual. Use `Clipping`.

## Fast

- It runs again when a value that it has read changes, up to once per frame. Only this visual is drawn again.
- No objects: no LINQ, no interpolated strings, no lambdas that capture, no `new` of classes. Warning `XUI003` finds some. Put a changing text in a `TextBlock`, which needs no string.
- Compute points when the data changes, in a `Computed<T>`, not in each drawing.
- What moves together with still things is a visual of its own.
- Thousands of marks are one path, not thousands of visuals.
