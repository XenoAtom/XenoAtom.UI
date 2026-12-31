---
title: Content that comes and goes
---

# Content that comes and goes

The window is built once, but parts of it can appear, disappear and repeat. `If`, `ForEach` and `ComputedVisual` do this.

<!-- given:
static class Client { public static Task<string> LoadNewsAsync(CancellationToken cancel) => Task.FromResult("Version 2.4 is out"); }
-->

```csharp
var isOpen = new State<bool>(true);

var panel = new VStack(
    new Switch("Send a copy").IsOn(isOpen),
    new If(isOpen, () => new TextBox { Name = "Address", Placeholder = "ada@example.com" }))
    .Spacing(8);
```

![A switch that is on, with a field for an address below it](../img/shots/changing-content-light.webp)

Turn the switch off, and the field is gone, together with its space.

## One thing or another

`If` takes a second function for the other case:

```csharp
var isOnline = new State<bool>(false);
new If(isOnline, () => new TextBlock("Connected"), () => new Button("Connect"));
```

The visual is created each time it appears, so a field starts empty again. Use `.KeepsContent(true)` to keep it, with everything the user has typed.

`If` or `IsVisible`? [`IsVisible`](layout.md#hide-something) hides a visual that always exists. `If` only creates it when it is needed.

## One visual per item

```csharp
var tracks = new BindableList<string> { "Intro", "Verse", "Chorus" };

var list = new ForEach<string, string>(
    tracks,
    static track => track,                         // the key
    track => new TextBlock(() => track.Value));    // the visual

var add = new Button("Add").Click(() => tracks.Add($"Part {tracks.Count + 1}"));
```

- **The key** must be different for each item, such as an id. The visual of a key stays as long as the key is in the list. If the order changes, the visual moves.
- **The visual** receives its item as a `State<T>`. Read `track.Value` in a function, so that it also follows when the item with this key is replaced.
- **The panel** is a `VStack` by default. Pass another one as the last argument, such as `new HStack()`.

The list can also be a function, which filters or sorts: `() => tracks.Where(…)`.

For more than about a hundred items, use a list control. It only creates visuals for the rows around those you can see.

## Anything else

A `ComputedVisual` creates its content again each time a value it reads has changed. It fits a value with several states, such as something that loads:

```csharp
var news = new AsyncState<string>(cancel => Client.LoadNewsAsync(cancel));

var view = new ComputedVisual(() => news.Value switch
{
    Loading => new Spinner(),
    Exception error => new TextBlock(error.Message).Color(ThemeColor.FaultInk),
    string text => new TextBlock(text),
});
```

Read only what decides which visual to show. A text inside it can follow its own values with a function, and then nothing has to be created again.

## Next step

You can now fill a window. [Bars, tabs and pages](navigation.md) help the user find their way around it.
