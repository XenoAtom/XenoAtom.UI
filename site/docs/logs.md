---
title: Log view
---

# Log view

A `LogView` shows output that never ends, such as the messages of a server or a build. Any thread can write to it.

<!-- given:
LogDocument log = new();
State<LogSeverity> level = new(default);
-->

```csharp
var log = new LogDocument();
var view = new LogView(log) { Name = "Build" };

// On any thread:
log.Add("Panel.cs");
log.Add(LogSeverity.Warning, "build", "Panel.cs is not used");
log.Add(LogSeverity.Error, "test", "Grid_SharesItsRoom has failed");
```

![Three lines with a time and a source. The warning and the error have their own colors](../img/shots/logs-light.webp)

- **The view follows** the newest line. When the user scrolls up, it stays there, and a bar says how many new lines there are.
- **The document** keeps the lines, even when no view shows it.
- **Text can be selected** over many lines and copied.

## It cannot fill the memory

The document keeps the newest 64 MiB of text and drops the oldest lines. Change it with `Limit`. Up to 16 MiB more can wait to be taken in, which is `QueueLimit`. If lines arrive even faster, some are dropped, and the log says how many. So a program that writes too much never stops your app.

## Show only some lines

```csharp
var view = new LogView(log).Filter(() =>
{
    var least = level.Value;
    return line => line.Severity >= least;
});
```

As in a [list](filter-and-group.md), read the value outside of the inner function.

## Search

```csharp
var term = new State<string>("");
var view = new LogView(log).SearchText(() => term.Value);

var bar = new HStack(
    new TextBox { Name = "Find" }.Text(term),
    new Button("Next").Click(() => view.FindNext())).Spacing(8);
```

All matches are marked, and `FindNext` goes to the next one. <kbd>F3</kbd> does the same.

## Output of another program

```csharp
using System.Diagnostics;

var start = new ProcessStartInfo("dotnet", "--info") { RedirectStandardOutput = true };
using var process = Process.Start(start)!;
while (await process.StandardOutput.ReadLineAsync() is { } line)
{
    log.Add(line);
}
```

Many programs write color codes for a terminal. The log shows these colors and ignores every other code, so foreign output cannot do any harm.

## Next step

For numbers that change all the time, see [live values](live-values.md).
