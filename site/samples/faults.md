---
title: "Faults"
layout: sample
---
## What to try

The app is a list of measuring stations with six faults. Nothing in the window names them. Start it with `--agent`, connect your agent with [the tools](../docs/agents.md), and ask:

> The app Stations is running. Use it like a person, and find what does not work, what cannot be read and what is slow. Say for each one where it is in the code.

The agent sees the same window as you, with a pointer of its own. You can also look for the faults yourself, with [the inspector](../docs/inspector.md).

## One of the faults

Add a station, and the title still says "60 stations". This is its code:

<!-- file: samples/Faults/MainWindow.cs -->
```csharp
new TextBlock($"{stations.Count} stations")
```

The text is made once. As a function, it would follow the list: `() => $"{stations.Count} stations"`. The agent gets the same hint, because the tool `ui_get` says of each property which values it follows.

## A test finds them too

The repository tests that the tools find all six. Each test asks as an agent does:

<!-- file: src/XenoAtom.UI.Mcp.Tests/FaultsTests.cs -->
```csharp
var text = Get(scope, "Text", "Each station");
Assert.Contains("its text is cut off", text);
Assert.Contains("Width = 300 (double, default NaN)", text);
```

The [readme of the sample](https://github.com/XenoAtom/XenoAtom.UI/blob/main/samples/Faults/readme.md) has the answers: what a person sees, where it is, and why.

## Read more

- [AI agents](../docs/agents.md)
- [Inspector](../docs/inspector.md)
- [Warnings](../docs/warnings.md) that the compiler gives for such code
