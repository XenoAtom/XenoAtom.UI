# Logs

<!-- given:
LogDocument log = null!;
State<LogSeverity> level = new(default);
TestApplication app = null!;
-->

```csharp
var log = new LogDocument();

var view = new LogView(log) { Name = "Build" };

// From any thread:
log.Add("Panel.cs");
log.Add(LogSeverity.Error, "test", "Grid_SharesItsRoom has failed");
```

`LogDocument` has the lines, and an app can keep it without a view. `LogView` shows them. It is a [list](lists.md), so it has rows only for what can be seen, and a million lines cost no more than a few.

- **Any thread writes**, also several at once. The view takes over what has come once for each frame.
- **The view follows the newest line** until somebody scrolls away, goes to another line or selects a text. Then the same lines stay where they are. A bar says how many are new, and a click on it or End goes there. `IsFollowing` reads and changes this.
- **A line has a color only when somebody must look at it**: from `LogSeverity.Warning` on. `Debug` and `Trace` are fainter.
- **A line break begins another line.** So does the 4,097th character of a line.
- **One document belongs to one view at a time.**

## Limits

| Property | By default | What happens |
| :--- | ---: | :--- |
| `Limit` | 64 MiB | The oldest lines go |
| `QueueLimit` | 16 MiB | For the lines that wait for the UI thread. When it is too busy, the oldest of them go, and are counted |

Where lines were dropped, the log says so: "1,204 lines are missing. They came too fast." No filter hides this. `DroppedCount` has the number for the app. `Clear` takes all lines away.

## Only some lines

```csharp
new LogView(log).Filter(() =>
{
    var least = level.Value;
    return line => line.Severity >= least;
});
```

As in a [list](lists.md#only-some-items-in-another-order), read what somebody chooses outside of the filter. A `LogLine` is only a number and its document. It reads its `Text`, `Source`, `Time` and `Severity` where they are, so a filter that does not make a string of them allocates nothing. Take a copy of what you want to keep: a line that has left the document is empty.

## Search

`SearchText` marks all matches, and `FindNext` and `FindPrevious` go from one to the next. After the last line the search goes on with the first one. A match that does not fit into its line is marked at the `…`.

```csharp
var term = new State<string>("");
var view = new LogView(log).SearchText(() => term.Value);

new HStack(new TextBox { Name = "Find" }.Text(term), new Button("Next").Click(() => view.FindNext()));
```

## Colors of a terminal

Many programs write escape sequences for a terminal. The log takes over the colors, bold, faint, underlined, struck through and inverse. A color that could not be read on the background becomes lighter or darker.

**All other sequences do nothing.** They come from programs that nobody controls, so none of them moves, clears or opens something. The text of a link is there, and its address is not. A sequence that is broken ends with its line. The filter, the search, a copy and a screen reader get the text without any sequence.

A style goes on in the next line only within one `Add`.

## What the user does

| With | It does |
| :--- | :--- |
| Up, Down, Page Up, Page Down, Home | Go to a line, and stay there |
| End | Goes to the newest line and follows it |
| A drag | Selects text, also over many lines. Above or below the view the lines move |
| Double click, triple click | Selects a word, or a line |
| Shift with a click or a key above | Selects from the last place to there |
| Shift+Left, Shift+Right | One character more or less |
| Ctrl+A, ⌘A | Selects all lines that are shown |
| Ctrl+C, ⌘C, the right button | Copies |
| F3, ⌘G on a Mac | Goes to the next match, and with Shift to the one before |
| Enter | Raises `Activated` |

A copy has the time and the source of each line that is selected from its start, with tabs between them. `GetSelectedText` gives it to the app.

A finger scrolls and does not select.

## The look

- `Wrapping`: by default a long line ends with `…`. So all lines have the same height, and the bar is exact.
- `ShowsTime`: in a narrow view the time goes first.
- `SourceWidth`: the width of the column with the sources. It is only there when a line has one.

The words are in [`UIStrings`](languages.md): `GetNewLines`, `GetDroppedLines`, `ToTheEnd` and `GetSeverity`. A `{0}` in them is the place of the number.

## For screen readers and tests

The log has the role `Log`. The name of a line begins with what matters most: "Error: Stopped after 3 tries, printing, 21:47:03.513". New lines are not announced, because nobody could listen to them.

```csharp
app.Find(Role.Button, "12 new lines").Click();
app.Find(Role.ListItem, "Error: Stopped after 3 tries, printing, 21:47:03.513");
```

Tests give the time to `Add`, or a `TimeProvider` to the document.

## What it costs

Each number is for a frame of 1920 x 1080 with 1,667 new lines, which is 100,000 lines each second. All rows show other lines then. Measured with `-- log` of the [benchmarks](development.md#benchmarks) on an Apple M4 Pro, on 2026-12-30:

| | UI thread and window thread | Allocated |
| :--- | ---: | ---: |
| It follows the newest line | 1.5 ms | 0 |
| Long lines wrap | 1.5 ms | 0 |
| A filter hides half of them | 1.7 ms | 0 |
| Somebody reads older lines | 1.3 ms | 0 |
| Only one new line | 0.1 ms | 0 |

- **`Add`** takes about 0.13 µs with one thread, and 0.25 µs with eight at once. It allocates nothing once the log is full.
- **A search** through a full log of 64 MiB takes 11 ms when it finds nothing. So does another filter, more or less: both look at all lines.
- **While nothing comes**, nothing runs.
