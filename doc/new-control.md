# A new control

This page leads the author of a control of the library from the control to its two renderers, its motion and its tests. The control here is a lever, which turns something on and off. All of its code runs in [a test](../src/XenoAtom.UI.Tests/NewControlPageTests.cs). For a control of your own app, [the guide](https://xenoatom.github.io/ui/docs/own-control/) is enough.

## 1. The control

A control knows what it does, and not how it looks. It has properties, events, the way of the pointer and of the keys, and a meaning for screen readers.

<!-- file: src/XenoAtom.UI.Tests/NewControlPageTests.cs -->
```csharp
public sealed partial class Lever : Pressable
{
    /// <summary>Called when a person or a program has moved the lever.</summary>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Toggled;

    /// <summary>Gets or sets whether it is on.</summary>
    [Bindable]
    public partial bool IsOn { get; set; }

    // What does not glide fades to its new color.
    protected override int FadingStates => base.FadingStates | (IsOn ? 4 : 0);

    protected override ControlRenderer GetRenderer(Skin skin) => skin.GetLever(this);

    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.Switch;
        semantics.Actions |= SemanticActions.Toggle;
        semantics.Toggle = IsOn ? SemanticToggle.On : SemanticToggle.Off;
    }

    // After hot reload, a person finds what they have changed.
    protected internal override void OnReloaded(Visual old) => IsOn = ((Lever)old).IsOn;

    protected override void OnPress()
    {
        IsOn = !IsOn;
        Raise(ToggledEvent);
    }
}
```

- **In a library of your own** write `protected override` where the code here has `protected internal override`.
- **Derive from** `Pressable` when it is pressed: it brings the pointer, Space, a press that is canceled, and `Press()`. `TakesEnter` is for buttons only, because in a dialog Enter belongs to the main button. Everything else derives from `Control`.
- **Properties** are `[Bindable]`. A type from outside, such as a list, is not copied.
- **Who changes the value** also raises the event. A write from the app raises nothing.
- **Parts that the app gives**, such as the content of a button, are children of the control. The renderer finds them through a property and gives them their place.
- **`FadingStates`** has one bit for each state that fades when an app wants [animated controls](motion.md). `IsHovered` has the 1 and `IsPressed` the 2.

## 2. The renderer in Timbre

Read the recipe in `artifacts/timbre/components/<name>.json` first. It has each size, color and state.

<!-- file: src/XenoAtom.UI.Tests/NewControlPageTests.cs -->
```csharp
public class TimbreLever : ControlRenderer<Lever>
{
    private const int Cap = 1;

    public static TimbreLever Default { get; } = new();

    public override SizeHints Measure(Lever control, MeasureContext context)
    {
        var height = context.Sizes.SmallIcon + 4;
        return new SizeHints(context.RoundUp(new SizeF64((2 * height) - 4, height)));
    }

    public override void Render(Lever control, DrawContext context)
    {
        DrawFace(control, context);
        var way = control.IsOn ? context.Bounds.Width - context.Bounds.Height : 0;
        using (context.Moving(Cap, new PointF64(control.IsRightToLeft ? -way : way, 0), Motion.Sixteenth))
        {
            DrawCap(control, context);
        }
    }

    protected virtual void DrawFace(Lever control, DrawContext context)
    {
        var (bounds, radius) = (context.Bounds, context.Sizes.ChoiceRadius);
        if (!control.IsEffectivelyEnabled)
        {
            context.Outline(bounds, radius, 1, ThemeColor.Line);
        }
        else if (control.IsOn)
        {
            context.Fill(bounds, radius, ThemeColor.Accent);
        }
        else
        {
            context.Surface(bounds, radius, ThemeColor.Well, Relief.Well);
        }
    }

    protected virtual void DrawCap(Lever control, DrawContext context)
    {
        var (bounds, size, radius) = (context.Bounds, context.Bounds.Height - 4, context.Sizes.CapRadius);
        var place = RectF64.FromSize(control.IsRightToLeft ? bounds.Right - 2 - size : 2, 2, size, size);
        if (!control.IsEffectivelyEnabled || control.IsOn)
        {
            context.Fill(place, radius, control.IsEffectivelyEnabled ? ThemeColor.OnAccent : ThemeColor.InkOff);
        }
        else
        {
            context.Surface(place, radius, ThemeColor.Cap, Relief.Cap);
        }
    }
}
```

- **Each part has a method** that is `protected virtual`, so that an app can replace one of them and keep the rest. Their names are the same in all renderers:

  | Method | Draws |
  | :--- | :--- |
  | `DrawFace` | The body, or what is behind the content |
  | `DrawCap` | What the user moves: a thumb |
  | `DrawMark` | The sign of a state: a tick, a line, a dot |
  | `DrawFocus` | The ring for the keyboard. The framework calls it. By default it is `context.FocusRing` around the control |
  | `DrawIcon` | An icon, with `context.Icon(Icons.Check, place, color)` |
  | `GetInk` | Returns the color of the text and of the icons |

- **Colors are roles**, `ThemeColor.Accent`, and never values. **Edges are reliefs**: `context.Surface(rect, radius, color, Relief.Key)` draws the color with its light and its shade, and in a high contrast a line. So there is no `if` for a theme.
- **Sizes come from `context.Sizes`** when a density or a larger text changes them, such as the height of a control or of an icon. The rest are constants in the renderer, with the numbers of the recipe.
- **Whole pixels.** At a scale of 1.25 or 1.5, a pixel is no whole unit. So measure with `context.RoundUp`, which takes the scale, and never with `Math.Ceiling`. A renderer that places visuals beside each other rounds each distance with `context.Round`, adds these numbers, and asks `context.Fits(length, room)` instead of `length <= room`: a sum of whole pixels can be a little more than the room that was measured for it. [One test](../src/XenoAtom.UI.Tests/ScaledTextTests.cs) looks at the texts of all pages of the Gallery at each scale.
- **Texts** are written with `context.Text(text, place, TextKind.Numeric, color)`, and `context.MeasureText` says how large they get.
- **Disabled** has no body: a line with `ThemeColor.Line`, and `ThemeColor.InkOff` for what is on it.
- **From right to left** the layout mirrors the children. What the renderer draws, it mirrors itself with `IsRightToLeft`.
- **It keeps nothing.** One object draws all controls. For something costly, such as a path, `Keep(control, create)` has one place for each control. What is made of a secret is never kept.
- **It allocates nothing**, also no closures and no strings.

## 3. The skins

`Skin` gets a method with the renderer of Timbre, and `DraftSkin` overrides it. A program without the control has neither of them, because only `GetRenderer` of the control calls the method. So never name a renderer elsewhere.

<!-- file: src/XenoAtom.UI.Tests/NewControlPageTests.cs -->
```csharp
// In Skin
public virtual ControlRenderer<Lever> GetLever(Lever lever) => TimbreLever.Default;
```

<!-- file: src/XenoAtom.UI.Tests/NewControlPageTests.cs -->
```csharp
// In DraftSkin
public override ControlRenderer<Lever> GetLever(Lever lever) => DraftLever.Default;
```

Draft is the proof that the control does not know its look. It has lines, no light, and square corners, and may measure as Timbre does:

<!-- file: src/XenoAtom.UI.Tests/NewControlPageTests.cs -->
```csharp
public class DraftLever : ControlRenderer<Lever>
{
    public static DraftLever Default { get; } = new();

    public override SizeHints Measure(Lever control, MeasureContext context) => TimbreLever.Default.Measure(control, context);

    public override void Render(Lever control, DrawContext context)
    {
        var (bounds, color) = (context.Bounds, !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsOn ? ThemeColor.AccentInk : ThemeColor.Ink);
        context.Fill(new RectF64(bounds.Left, bounds.Center.Y - .5, bounds.Right, bounds.Center.Y + .5), color);
        var isAtEnd = control.IsOn != control.IsRightToLeft;
        context.Fill(RectF64.FromSize(isAtEnd ? bounds.Right - bounds.Height : bounds.Left, 0, bounds.Height, bounds.Height), control.IsHovered ? ThemeColor.Accent : color);
    }
}
```

A look that is an arrangement of other visuals is a [`ComposedRenderer`](https://xenoatom.github.io/ui/docs/own-renderer/#build-it-from-visuals). The library itself draws, because that costs less.

## 4. Motion

A renderer draws the state of now, and the framework goes there softly, with the times of the [app](motion.md#speed-and-times). First decide on which side of the [table](motion.md) the control is, and say it in its page and its tests: what the hand holds, points at or scrolls never moves, and what changes after a finished action does.

- **A color fades** when its state has a bit in `FadingStates`. What begins, such as hover, is there at once. A control that stands in a row, such as an item of a list, has no bit for hover: its fades would follow the pointer as a trail.
- **A part glides** with `context.Moving(part, offset)`. It has no time of its own, so an app changes all controls at one place.
- **What repeats** is a `Pulse` when it stays at its place, and a `context.Looping` when it goes somewhere. It is never a timer.
- **A value that the machine tells in steps** glides evenly with `context.Following`.
- **With reduced motion** parts jump and colors still fade. There is nothing to do for this.

## 5. The tests

<!-- file: src/XenoAtom.UI.Tests/NewControlPageTests.cs -->
```csharp
[TestMethod]
public void Lever_KeepsTheContract() => ControlContract.Verify(
    static probe => new Lever { Name = "Pump" }.OnToggled(probe.Acted),
    new ContractOptions { Change = static lever => ((Lever)lever).IsOn = !((Lever)lever).IsOn });

[TestMethod]
public void Lever_LooksLikeTimbre() => StateSheet.Capture(static () => new Lever(), new StateSheetOptions { States = [ControlState.Normal, s_on, .. s_more] }).Verify();

private static readonly ControlState s_on = new("On", static (app, lever) => lever.Toggle());

private static readonly ControlState[] s_more = [ControlState.Hovered, ControlState.Pressed, ControlState.Focused, ControlState.Disabled];
```

- **`ControlContract`** checks what each control must do. [Testing](testing.md#controls-of-your-own) has the list. Leave out a check only with a reason that somebody else understands.
- **`StateSheet`** draws all states, themes and densities. Look at it at 200 % beside the recipe before you keep it. Add the states that the control has itself.
- **What the control is for** needs tests of its own: the values, the events and the keys.
- **Its words:** a text that the control shows by itself, such as the name of a small button in it, is a member of [`UIStrings`](https://xenoatom.github.io/ui/docs/languages/) and comes from `UIStrings.Of(this)`.
- **The random window:** add the control to `ExploreControlsTests`, and run it once with `XAUI_RANDOM=100000,7`. `XAUI_SEEDS=70217,71073` replays only the seeds that have failed.
- **A program without it:** add its name to the list of `eng/native/check.sh`.

## 6. The page in the gallery

`samples/Gallery/Pages/` has the pages. A page is data, and the window and the tests make their visuals from it:

<!-- file: src/XenoAtom.UI.Tests/NewControlPageTests.cs -->
```csharp
new("Lever", Group, Icons.Power, "Turns something on or off, and shows it from far away.")
{
    Stage = static () =>
    {
        var lever = new Lever { Name = "Pump" };
        return new Stage(lever, Knob.Switch("IsOn", lever.Bind.IsOn), Knob.Switch("IsEnabled", lever.Bind.IsEnabled));
    },
    Examples = [new("Off", "A lever without a body cannot be moved.", static () => new Lever { Name = "Locked", IsEnabled = false })],
    Sample = ("LeverSample.cs", LeverSample.Create),
    Keys = [("Space", "Moves the lever")],
    Guide = new WebPage("docs/levers/", "Levers"),
}
```

- **`Stage`** is one live control, with the properties that a person changes to understand it. A list or another control that takes the whole width sets `FillsWidth = true`.
- **Values are words.** A person reads `Not set` (`Knob.NotSet`), or what an empty value means there, such as `Automatic`. `null`, `NaN` and `true` belong into the code of the sample, and `GalleryTests` fails when a page shows them.
- **`Examples`** show its kinds and its states.
- **`Sample`** is a file in `Samples/`. It compiles, and the page shows its text, so write it as an app would.
- **`Guide`** is the page of the guide about it, from the list in `Shell/Website.cs`. The page also links to the page of the control on the website, except when it sets `IsControl = false`.
- **`GalleryTests`** draws the page in all themes, densities, skins and directions, uses it at random, and checks the contract of the stage. It fails for a control without a page.
- **The page finds its columns itself.** In a wide window the code stands beside the control, and the examples stand beside each other. So give a control only a `Width` when it needs one, and not to make the page look right.
- **`GalleryWidthTests`** opens the page in windows from 420 to 2,800 units, and fails when it leaves room or cuts something off.
- **`GalleryLargeTextTests`** opens the page with texts of 200 %, also in a window of 420 units, and fails when a side of a control is cut off. A `WrapStack` or a `MaxWidth` helps, and a fixed `Width` is at most 280.

```sh
dotnet run --project samples/Gallery -- --page Lever --theme Aubade
```

The [gallery](https://xenoatom.github.io/ui/docs/templates/#samples) has more options. An agent starts it with [`app_start`](agents.md).

## 7. Before it is done

- [ ] The sheet looks like the recipe in three themes, and right in Draft.
- [ ] Each action works with the keyboard alone, and a screen reader says role, name and value.
- [ ] `ControlContract` passes, in `XenoAtom.UI.Checked.Tests` too.
- [ ] The gallery has a page for it, and the guide in `site/docs/` says what an app writes.
- [ ] `Counter` has not grown.
