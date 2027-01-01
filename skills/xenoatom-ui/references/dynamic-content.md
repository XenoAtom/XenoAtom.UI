# Content that comes, goes or repeats

| You want | Use | Its visual |
| :--- | :--- | :--- |
| Hide, and keep everything in it | `.IsVisible(() => …)` | Always exists |
| One thing or nothing, or another | `If` | Is created at each appearance. `.KeepsContent(true)` keeps it |
| One visual for each item, up to about 100 | `ForEach` | Stays as long as its key |
| One of several states of a value | `ComputedVisual` | Is created again at each change of what the function reads |
| Hundreds of items or more | `ListView`, skill `xenoatom-ui-data` | Only for the rows in view |

```csharp
new VStack(
    new Switch("Send a copy").IsOn(isOpen),
    new If(isOpen, () => new TextBox { Name = "Address" }),
    new If(() => tracks.Count == 0,
        () => new TextBlock("No tracks").Color(ThemeColor.InkSoft),
        () => new ForEach<string, string>(
            tracks,                                         // BindableList<T>, or () => a filtered IEnumerable<T>
            static track => track,                          // the key: unique
            track => new TextBlock(() => track.Value))));   // track is a State<string>
```

- **`ForEach`** gives its function a `State<T>`. Read `.Value` inside a function, so that the visual follows when the item of this key is replaced. In a handler, read `.Value` when it runs.
- Its panel is a `VStack` without spacing. Pass another as the last argument: `new HStack().Spacing(8)`, `new WrapStack()`.
- **`ComputedVisual`**: read in its function only what decides *which* visual to show. Texts inside follow their values on their own. Otherwise a field loses its focus and text with each change.

```csharp
new ComputedVisual(() => report.Value switch
{
    Loading => new Spinner(),
    Exception error => new TextBlock(error.Message).Color(ThemeColor.FaultInk),
    string text => new TextBlock(text),
});
```

## A part as a class

A method that returns a `Visual` is enough for most parts. A part with properties is a `Component`:

```csharp
public sealed partial class Rating : Component
{
    [Bindable]
    public partial int Stars { get; set; }

    protected override Visual Build() => new HStack(
        new Button("−").Click(() => Stars--).IsEnabled(() => Stars > 0),
        new TextBlock(() => $"{Stars} of 5"),
        new Button("+").Click(() => Stars++).IsEnabled(() => Stars < 5)).Spacing(8);
}
```

```csharp
new Rating().Stars(3);
new Rating().Stars(stars);   // State<int>: two-way
```

- `Build` runs once, when the component comes into a window. So set its properties before, or read them in functions.
- The generator writes the fluent methods for your `[Bindable]` properties too.
- A `Component` contains an exception of its content: only its place shows the error. Put parts that can fail, such as a preview, into one.
- Something to stop, such as a timer: override `OnAttached` and `OnDetached`, and call the base.

More: <https://xenoatom.github.io/ui/docs/changing-content.md>, <https://xenoatom.github.io/ui/docs/tree.md>
