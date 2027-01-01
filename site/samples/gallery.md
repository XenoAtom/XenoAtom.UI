---
title: "Gallery"
layout: sample
---
## What to try

- Pick a control in the list, and change its properties on the right. The code below follows.
- Press the button for the look, and try another theme, a larger text or right to left.
- Open *Synthesizer*, *3D scene* or *Spreadsheet*: a page can be a small app.
- Begin with one page: `dnx XenoAtom.UI.Demo.Gallery -- button --theme aubade`.

## The code on a page is the code that runs

Each sample is one short file. The Gallery compiles it, and shows the same file as text, so what you copy works. This one makes a spinner of its own, and uses it for a whole part of the window:

<!-- file: samples/Gallery/Samples/SpinnerSample.cs -->
```csharp
// Six petals that open one after the other.
private static SpinnerLook Flower { get; } =
    new(TimeSpan.FromSeconds(1.8), [
        LoopMark.Dot(4.5),
        .. LoopMark.Bar(5, 7.5)
            .Scale(LoopValue.Wave(.45, 1))
            .Opacity(LoopValue.Wave(.4, 1))
            .Ring(6, radius: 7.5),
    ]);

public static Visual Create() => new HStack(
    new Spinner { Look = Flower }.Height(56),
    new VStack(
        Row("Reading 214 packages"),
        new Button(Row("Installing"))
            .Primary())
        .Spacing(12)
        .Use(Flower)).Spacing(24);
```

The spinner inside the button has the color of its text, and needs no code for it.

## A control with another look

The Gallery draws some buttons as cards. It does not write a new button for that. It takes the usual renderer, and changes how large the button is and where its content goes:

<!-- file: samples/Gallery/Looks/CardButton.cs -->
```csharp
internal sealed class CardButton : TimbreButton
{
    private const double Width = 146;

    public static new readonly CardButton Default = new();

    public override SizeHints Measure(Button control, MeasureContext context)
        => context.Content(control, new InsetsF64(12, 10), TextKind.Body)
            .AtLeast(new SizeF64(Width, context.Sizes.Control + 12));
```

Keys, focus and what a screen reader says stay those of a `Button`.

## Read more

- [All controls](../controls/readme.md), with the same samples
- [Write a renderer](../docs/own-renderer.md)
- [Themes and skins](../docs/themes.md)
