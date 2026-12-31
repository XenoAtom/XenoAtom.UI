# Canvas

<!-- given:
Canvas canvas = null!;
void Begin(PointF64 place) { }
void GoOn(PointF64 place) { }
void End() { }
-->

A `Canvas` is a plane on which the app draws, such as a plan, a map, a seating plan or a page for a pen. What the user presses or moves on it is a `CanvasNode`.

```csharp
var design = new Card("Design") { Area = RectF64.FromSize(0, 0, 160, 80) };
var release = new Card("Release") { Area = RectF64.FromSize(240, 120, 160, 80) };

var plan = new Canvas
{
    Name = "Plan",
    Description = "Release waits for design",
    CanNavigate = true,
    ShowsAll = true,
    Nodes = { design, release },
    Ground = context => context.Line(design.Area.Center, release.Area.Center, 2, ThemeColor.InkFaint),
};

public sealed class Card : CanvasNode
{
    public Card(string name) => (Name, CanMove, CornerRadius) = (name, true, 8);

    protected override void OnDraw(CanvasContext context)
    {
        context.Surface(context.Bounds, CornerRadius, ThemeColor.Float, Relief.Float);
        context.Text(Name, context.Bounds.Deflate(12), TextKind.LabelStrong, ThemeColor.Ink);
    }
}
```

`samples/Gallery` has a page with the furniture of a room, a plan of cards, a page to draw on, and the seats of a cinema.

## What draws

- **`Ground`** draws below the nodes, and **`Overlay`** above them. They are functions of the app.
- **A node** draws itself in `OnDraw`. The zero is its upper left corner, and `context.Bounds` has its size.
- **It draws again when something changes that it has read**, as everything in this framework. The line above reads the places of two nodes, so it follows when one moves.
- **A move costs nothing for the node:** it keeps its picture. So do not read `Area` in `OnDraw`. After a zoom all that is seen draws again, sharp at each size.
- **What is out of view** is not drawn. On the ground, `context.Bounds` is the part of the plane that is seen: leave out what is not in it when there is much.

`CanvasContext` draws in the units of the plane:

| Method | What it draws |
| :--- | :--- |
| `Fill`, `Outline` | A rectangle, also with round corners |
| `Line` | From one point to another, or along a path |
| `Surface` | A card with the light and the shadow of the theme. In a high contrast it has a line |
| `Icon` | An icon in the middle of a place |
| `Text` | A text in as many lines as there is room for. It returns their height |
| `Recorder` with `Transform` | Everything else of XenoAtom.Drawing |

- **Colors** come from the theme, as everywhere. `GetColor` gives one to the recorder.
- **`Hairline`** is a width that is as thin at each zoom.
- **Far away** small texts cannot be read. Look at `Zoom`, and leave them out.
- **Large texts:** they follow the size that the user has chosen, and a node keeps its size. Use the height that `Text` returns, or give the node more room.

## Nodes

A `CanvasNode` is a visual. So it can have a tooltip, a context menu, a cursor and styles, and a test finds it by its name.

- **`Clicked`** occurs when somebody presses it, with the pointer, Enter or Space.
- **`CanMove`** lets the user move it. `Area` follows the pointer, and `Moved` occurs once at the end, with the place before: this is what an app needs to undo it. Escape during a move brings it back.
- **`Grid`** of the canvas is the distance of the lines on which a moved node stands.
- **The order:** a later node lies above an earlier one. One that the user moves comes to the top, and `Nodes.MoveToTop` does the same.
- **Which nodes are chosen** belongs to the app: a value of its own, such as a `[Bindable]` property of the node that `OnDraw` reads.

## What is seen

- **`Zoom` and `Origin`** say it: how large everything is, and which point of the plane is at the upper left corner.
- **`ShowsAll`** shows all nodes in the middle, and never larger than they are. It stays so when the window changes, until the user moves or zooms. `MinZoom` and `MaxZoom` are limits for the user, and not for it.
- **`Extent`** says what there is to see when the drawing is more than its nodes. The user cannot leave it. Without `CanNavigate`, a canvas is as large as its extent.
- **`ZoomBy`** zooms around a point, for a button. `ActualZoom` and `Seen` tell what is seen now.
- **`ToPlane` and `ToView`** go from a place in the canvas to a point of the plane, and back.

With `CanNavigate` the user does it:

| What | With |
| :--- | :--- |
| Zoom | The wheel, two fingers with Ctrl (Cmd on a Mac), `+` and `-` |
| Move what is seen | A drag on the ground, or with the middle button anywhere, two fingers, Shift with the arrows |
| Show all | `0` |
| Go to another node | The arrows. One that is out of view comes into view |
| Move a node | A drag, or Alt with the arrows. With Shift too, by one unit |

While `Zoom` or `Origin` follows a function, only this function changes what is seen. So does one for `ShowsAll` while it says yes. A node whose `Area` follows one cannot be moved.

In a page that scrolls, the wheel scrolls the page, and zooms with Ctrl or Cmd.

## A pen

An app that takes the press gets the pointer until the button is up, also outside of the canvas:

```csharp
canvas.PointerPressed += (_, ref e) =>
{
    if (e.Button == PointerButton.Left)
    {
        e.IsHandled = true;
        Begin(canvas.ToPlane(e.GetPosition(canvas)));
    }
};
canvas.PointerMoved += (_, ref e) => GoOn(canvas.ToPlane(e.GetPosition(canvas)));
canvas.PointerReleased += (_, ref e) => End();
```

Draw the line that grows in `Overlay`, and the ones that are done in `Ground`. Then only one line draws again while the pen moves.

## For a person who does not see it

- **`Description`** of the canvas says what is there, and what it means.
- **Each node** needs a `Name`. A node with a handler for `Clicked`, or with `CanMove`, is reached with Tab and the arrows, and a screen reader finds all of them.
- **What a node is connected with** is only a line in a picture. Say it in the `Description` of the node, with its state: "Not started. Waits for Design and Prices". The plan in the gallery does so.
- **A move** works with the keys, too, and a screen reader says which.

## What it does not do

- **Nothing is mirrored** from right to left. A plan has the same places for everybody.
- **No controls in it**, such as a text box that zooms. Open a `Popup` at the node to change something.
- **Very many things:** each node is a visual. For more than some thousand, draw them in `Ground`, and find them there with `ToPlane`.
