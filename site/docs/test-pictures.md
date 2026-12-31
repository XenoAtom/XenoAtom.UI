---
title: Pictures and trees in tests
---

# Pictures and trees in tests

Compare what a window contains as text, and how it looks as a picture. Then you notice a change you did not intend.

<!-- given:
TestApplication app = null!;
sealed partial class Knob : Control { protected override ControlRenderer GetRenderer(Skin skin) => null!; }
-->

```csharp
app.ExpectTree("""
    Window "Counter"
      …
      Button "Click"
    """);
```

The tree has the role and the name of everything a user can perceive. A line with only `…` stands for any number of lines. If the tree is different, the test fails and shows both.

For a new test, print the tree and copy what matters:

```csharp
Console.WriteLine(app.GetTree());
```

## Tree or picture?

| You want to notice | Compare |
| :--- | :--- |
| A missing button, a wrong text, a wrong order | The tree |
| A wrong color, a text that is cut off, a control in the wrong place | A picture |

Start with trees. A change is one line in a diff, and a new color does not break them.

## Take a picture

```csharp
app.Capture().Save("window.png");
app.Find(Role.Button, "Click").Capture().Save("button.png");
```

![The picture of a window, and the picture of only its button](../img/shots/test-pictures-light.webp)

The CPU draws the picture with the built-in font, so it does not depend on the graphics card or on installed fonts. Passwords are covered.

## Compare two pictures

```csharp
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Inspection;

var before = app.Capture();
app.Find(Role.Button, "Click").Hover();

var comparison = BitmapComparison.Compare(before, app.Capture());
if (!comparison.IsEqual)
{
    comparison.CreateMarkedBitmap()?.Save("difference.png");
}
```

The marked picture shows where the two differ.

To keep pictures in files and compare them in each run, use a tool for snapshots. Our own tests use [Verify](https://github.com/VerifyTests/Verify), with [one short file](https://github.com/XenoAtom/XenoAtom.UI/blob/main/src/XenoAtom.UI.Tests/Snapshots.cs) that you can copy.

> [!NOTE]
> Verify costs a fee for organizations with revenue. `XenoAtom.UI.Testing` does not need it.

## All states in one picture

You have a control or a renderer of your own? Draw it in all states and themes at once:

```csharp
StateSheet.Capture(static () => new Knob()).Save("knob.png");
```

![A table of buttons: normal, hovered, pressed, focused and disabled, in three themes and three sizes](../img/shots/test-pictures-states-light.webp)

And check that it behaves like a control should:

```csharp
ControlContract.Verify(static () => new Knob().Name("Gain"));
```

This checks more than ten rules. For example: it has a name, <kbd>Tab</kbd> reaches it and leaves it, it can be read with high contrast, and it uses no memory while it is hovered.

## When a test fails on another computer

Let a failed test save its last actions, the tree and a picture. Put this into the test project:

```xml
<ItemGroup>
  <RuntimeHostConfigurationOption
    Include="XenoAtom.UI.Testing.RecordFolder" Value="TestRecords" />
</ItemGroup>
```

Tell your CI to keep the folder `TestRecords`.

## Next step

While the app runs, look inside it with the [inspector](inspector.md).
