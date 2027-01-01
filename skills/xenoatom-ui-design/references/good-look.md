# A professional look

```csharp
new EdgeLayout()
    .Top(new ToolBar(open, save))
    .Bottom(new StatusBar(new StatusItem("Files").Value(() => $"{count.Value}")))
    .Center(new Splitter(
        new Plate(places) { IsQuiet = true, Padding = default },     // navigation: a list touches the edges
        new Plate(new VStack(
            new TextBlock("Services").Kind(TextKind.Heading),
            new TextBlock("12 run, 1 has failed").Color(ThemeColor.InkSoft),
            details).Spacing(8))) { Share = .25 });
```

## The window

- **Panes are `Plate`s** side by side, in a `Splitter` or `EdgeLayout`. The gap between them is the line. No cards, no frames, no shadows.
- **One task and one title for a plate.** Groups in it are 16 apart, controls 8, a label and its control 4. Padding 12 to 16.
- **Places:** navigation left, work in the middle, details right, state of the app in the `StatusBar`. Actions of an item are beside or in the item.
- **Fields have a width for their content.** `Form { MaxWidth = 420 }`, not a text box over 1,200 units.
- **Lists and grids touch the edges of their plate.** Only text and controls have padding.
- **An empty place says what to do:** "No music yet. Drop a folder here", with the button for it.
- **Narrow windows:** show one pane at a time below about 640 units.

## Text

| Kind | For |
| :--- | :--- |
| `Headline` | The title of a page |
| `Title` | The one thing that a pane is about |
| `Heading`, `Subheading` | The title of a plate, of a group |
| `Body` | The default. Needs no call |
| `Caption` with `InkSoft` | The second line, a time, a hint |
| `Overline` | The label of a group or a column |
| `Code`, `Numeric` | Paths and code, numbers below each other |
| `Readout` | The one number of a plate |

At most three kinds in a pane. Order comes from `Ink`, `InkSoft` and `InkFaint` more than from size.

## Color

- `Accent` is what the user does: main action, selection, focus. `Signal` is what the machine does: progress, live curves.
- A pane without any accent is fine.
- An action that destroys is `.Kind(ButtonKind.Danger)`: red text, not a red area.
- No gradients and no glow as decoration.

## Words

| Instead of | Write |
| :--- | :--- |
| OK, Yes | The verb: Remove, Restart |
| Are you sure? | Remove melody.printing? |
| Invalid value | Use a number from 1 to 65535 |
| Oops! Something went wrong | Backup failed: the disk is not there |
| Successfully updated! | Update 1.8.2 is installed |
| No data | What is missing, and how to get it |

- Only the first word has a capital: "Start with the system".
- `Remove…` with three dots asks something before it acts.
- An error stays where it happened, and says what works.

## Numbers

Right-aligned in a column, with a quiet unit after a space: `14.2 MiB`. No value is a dash, never 0. A live number changes at most four times a second.

## Before you are done

- [ ] Light, dark, `Theme.Marcato`
- [ ] `TextScale = 2`, and the smallest size of the window
- [ ] Long names, no items, one item, 10,000 items
- [ ] An error, and work that runs
- [ ] Only with the keyboard
