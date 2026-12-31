# Inspection

<!-- given:
AppInspector inspector = null!;
NodeRef target = default;
-->

`AppInspector` tells what is in a running app, and does what a person could do. Tests, agents and screen readers use it, so they all see the same. An app that does not call it does not contain it: NativeAOT removes it.

[Diagnostics](diagnostics.md) has the other half: why something changed, and what each frame costs.

```csharp
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Inspection;

// On the UI thread
var inspector = AppInspector.Get(Application.Current);
var snapshot = inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Semantic });
Console.WriteLine(snapshot.ToString(includeNumbers: true));

foreach (var node in snapshot.Nodes)
{
    if (node is { Role: Role.Button, Name: "Click" })
    {
        inspector.Perform(node.Target, SemanticActions.Press, ActionOrigin.Agent);
    }
}
```

```text
Window "Counter" [1]
  TitleBar [3]
    Text "Counter" [5]
    Button "Minimize" [7]
    Button "Maximize" [8]
    Button "Close" [9]
  Text "Clicked 0 times" [11]
  Button "Click" [12]
```

- **Two trees:** the semantic one has what a person perceives. The visual one has each visual, also each panel.
- **A snapshot is a value.** It can go to another thread, does not change, and keeps no visual alive.
- **Limits:** `MaxNodes` and `MaxTextLength`. `OmittedVisuals` and `CutTexts` tell what is missing.
- **A visual has a number** that is unique in the app and never used again. `NodeRef` adds a version, which changes when the visual leaves its window. So an old one finds nothing, and `Perform` returns `false`.
- **`Id` is a name for code:** `new Button("Save").Id("save")`. Nobody sees it and nobody translates it. `DuplicateIds` lists the ones that a window has twice.
- **`Perform`** does one of the actions that a node offers, and says who asks. `ActionOrigin.IsFromProgram` is true for each test and each agent. A visual gets the origin in `OnAction`.
- **`TurnEnded`** is called after each turn in which something ran, also when nothing was drawn.

## Only what has changed

`AppInspector.Semantics` tells its listeners each change of the semantic tree, so nobody has to compare snapshots. A bridge to a screen reader uses it, and a tool that waits for something:

```csharp
using var listening = inspector.Semantics.Listen(update =>
{
    foreach (var node in update.Nodes)
    {
        Console.WriteLine($"{(update.IsWhole ? "is" : "is now")} {node}");
    }
});
```

- **The first update** of each window is its whole tree. It comes before `Listen` returns. Later ones come at the end of a turn, and only when something has changed.
- **An update** has the nodes that are new or another one, for each node with other nodes in it the whole list of them in their order, and the nodes that are gone. `Window.Focus` is always a node of the tree.
- **A place is one in the node around it,** at the end of a motion. So a panel that moves is one node, and nobody hears of each step.
- **A reader that comes back** gets the whole tree again, and so does one that has thrown an exception.
- **`Announcements`** are the texts of `Window.Announce`, for a screen reader.
- **It costs nothing while nobody listens.** With a reader, each visual is described once, and again when a value has changed that `Describe` has read. An app at rest does nothing.

## Pictures

`Render` draws the last scene of a window again with the CPU, so it needs no display and no GPU. `RenderAsync` waits until all changes are in a scene, and makes the pixels on another thread, so it holds up no handler.

```csharp
var picture = await inspector.RenderAsync(new PictureRequest { Target = target, Scale = 2 });
if (picture.IsReady)
{
    picture.Bitmap.Save("button.png");
}
```

- **What it shows:** a window, a visual with room for the mark of its focus, or a `Region` of the window. `Origin` and `Scale` tell where a pixel is in the window. `IsCut` tells that a part is outside of the window, and `CoveredBy` which popup or dialog lies over it.
- **Scale:** text and shapes are drawn again, so they are sharp with each scale.
- **`ShowNumbers`** puts a frame and the number of its visual around each node.
- **Secrets are not in it:** a plain area is in their place, because a password box can show its text for a moment. What had a secret in it and fades out is left out until it is gone. In the first picture of a window, and until its next scene, this is so for all that fades, because nobody has looked before. `ShowSecrets` turns this off, for a test of its look.
- **`BitmapComparison`** compares two pictures, see [Testing](testing.md).

## Details and properties

```csharp
var details = inspector.GetDetails(target)!;
Console.WriteLine($"{details.Renderer}, turned off by {details.DisabledBy}");
foreach (var property in details.Properties)
{
    Console.WriteLine($"{property.Type} {property.Name} = {property.Value}");
}

inspector.SetProperty(target, "Kind", "Primary");
```

- **`GetCommands`** tells what can be done in a window now: the text, the keys and the state of each [command](https://xenoatom.github.io/ui/docs/commands/). Those of a secret are left out.
- **`GetDetails`** tells the size that a visual wants, which visual turns it off, which popup or dialog lies over it, what draws it, which styles count and who has set them, and its properties.
- **`Origin`** tells where a value comes from, through each function up to the values that somebody has written:

  ```text
  Button.IsEnabled [21] = False
    function in SettingsWindow.cs:48 = False
      Settings.IsChanged = False
  ```

  A function that has read nothing which can change says so: its value stays as it is for ever, and most often this is an error. A function that fails has its exception in `Error`.
- **`Reads`** tells which values of the app the layout and the group of a visual have read. A change of one of them wakes them. The properties of the visuals themselves, such as `Width`, are not there, because all of them count anyway.
- **`IsDefault`** and `Default` compare a property with the value in its declaration, so the ones that somebody has set are found at once. For a property of its base class, such as `HorizontalAlignment`, a control states another default when each of its constructors sets it to a constant, in a statement of its own and not in an `if`; the class has to be `partial`. For a property of its own that the constructor sets, it states the default with `[DefaultValue(…)]`. Both are `null` when the declaration has neither a constant nor a value that its type has of itself, such as `ThemeColor.Accent`: other code could tell a secret. The range of a number is in `Node.Range`.
- **`SetProperty`** writes as code does. A property that follows a `State` writes to the `State`. One that follows a function refuses.
- **`OverrideProperty`** gives also such a property another value, until `ResetProperty` gives the function back or the app binds the property again.
- **Text** is the same in each culture. `null` is `null`, and an empty string is an empty text.
- **A secret** has no properties here, and neither has a visual in it.

## What a visual tells

`Describe` fills a `Semantics`: role, name, value, states and actions. It can also have a range, a position in a list, a help text, an error and the visual that is its label. With `IsSecret`, only the number of characters of the value gets out, and nothing of what is in the visual. A help text or an error that has the value in it is only `•••`. A layer that belongs to it or stands at it, such as a list of suggestions, is as secret as the visual.

The value of a [`TextArea` or a `CodeEditor`](https://xenoatom.github.io/ui/docs/code-editor/) with more than 16,384 characters is only the text around the caret. `ValuePart` says then where it begins and how long the whole text is, and such a node has no `SetValue`: who writes back what they have read would delete the rest. An agent and a test select a part and type instead.

Read only what notifies its readers there: a bindable property, a `State`, or something that comes from them. A screen reader does not hear of a plain field that changes. [`Explore`](testing.md#explore-an-app) finds this.
