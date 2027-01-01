# It is at the wrong place

Take a `ui_screenshot`, then `ui_get` of the node and of its parent. It has the size it got, the size it wants, margin, padding, alignment, and what the layout has read.

| You see | Usual cause | Repair |
| :--- | :--- | :--- |
| Text ends with `…` or is cut | A fixed `Width` or `Height`, or an `HStack` without room | `MinWidth`, `.Grow(1)`, `.Wraps()`, or a `Grid` |
| A control is far too wide | It takes the width of its `VStack` | `HorizontalAlignment.Start`, `MaxWidth` |
| The content is small in the corner | The content of the window has its natural size | `.Stretch()`, or an `EdgeLayout` with `Center` |
| A list is empty or has one row | It is in a `VStack` or `ScrollViewer`, without a height | Put it into the center of an `EdgeLayout`, without a `ScrollViewer` |
| Nothing scrolls | `ScrollViewer` in a `VStack` gets all the height it wants | `.Grow(1)`, or the center of an `EdgeLayout` |
| Labels and fields do not line up | Several `HStack` below each other | `Form` or `Grid` |
| A second title, doubled buttons | An own title bar in the content | `window.TitleBar` |
| A gap at an edge | `Padding` and `Margin` of two levels | `ui_get` of each level |
| It jumps when text changes | The width follows the text | `MinWidth`, or `TextKind.Numeric` for numbers |

- Try the repair first with `ui_set`, then write it in the code.
- `ui_look` with another size of the window, a text scale of 2 and `RightToLeft` shows what else breaks.
- `ui_screenshot` with `keep` and `compare` proves that nothing else has moved.
