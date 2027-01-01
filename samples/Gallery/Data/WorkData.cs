// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A project, a task in it, or the row that brings more of them.</summary>
internal sealed partial class Work(string name, IconData? icon, ThemeColor hue)
{
    private int _changes;

    public IconData? Icon { get; } = icon;

    public ThemeColor Hue { get; } = hue;

    public BindableList<Work> Items { get; init; } = [];

    public bool IsProject { get; init; }

    /// <summary>Gets what a row that stands for more items brings.</summary>
    public Work[] More { get; init; } = [];

    public bool IsMore => More.Length > 0;

    /// <summary>Gets whether it is a task that somebody can finish.</summary>
    public bool IsOpen => !IsProject && !IsMore && !IsDone;

    public Work? Parent { get; set; }

    [Bindable]
    public partial string Name { get; set; } = name;

    [Bindable]
    public partial string? Detail { get; set; }

    [Bindable]
    public partial string? Time { get; set; }

    [Bindable]
    public partial bool IsStarred { get; set; }

    [Bindable]
    public partial bool IsRunning { get; set; }

    [Bindable]
    public partial bool IsDone { get; set; }

    /// <summary>Gets or sets the files that have changed: of a project those of its tasks, and of another one its own.</summary>
    public int Changes
    {
        get => IsProject ? Sum(Items, static work => work.Changes) : IsDone ? 0 : _changes;
        init => _changes = value;
    }

    /// <summary>Gets what has to be done for it. Who checks a step sees the number in the tree change.</summary>
    public WorkStep[] Steps { get; init; } = [];

    /// <summary>Gets how many steps are still open. A project has those of its tasks.</summary>
    public int OpenSteps
    {
        get
        {
            var count = IsProject ? Sum(Items, static work => work.OpenSteps) : 0;
            foreach (var step in Steps)
            {
                count += step.IsDone ? 0 : 1;
            }

            return count;
        }
    }

    /// <summary>Gets the last thing that somebody has written about it.</summary>
    public string Text { get; init; } = "";

    public Work Add(string name)
    {
        var work = new Work(name, Icons.Edit, ThemeColor.Chart2) { Parent = this, Time = "now", Text = "Write here what has to be done." };
        Items.Insert(0, work);
        return work;
    }

    public void ShowMore()
    {
        var items = Parent!.Items;
        var index = items.IndexOf(this);
        items.RemoveAt(index);
        foreach (var work in More)
        {
            work.Parent = Parent;
            items.Insert(index++, work);
        }
    }

    /// <summary>Counts something of all tasks, also of those that are in another task.</summary>
    private static int Sum(BindableList<Work> items, Func<Work, int> count) => items.Sum(work => count(work) + Sum(work.Items, count));
}

/// <summary>Something to do for a task.</summary>
internal sealed partial class WorkStep(string name, bool isDone = false)
{
    public string Name => name;

    [Bindable]
    public partial bool IsDone { get; set; } = isDone;
}

/// <summary>The projects of a small studio that makes apps for sailors.</summary>
internal static class WorkData
{
    public static BindableList<Work> Create()
    {
        var work = new BindableList<Work>(
        [
            Project("Tide Tables", "High and low water for 3,400 harbors, also without a network.",
                new Work("Draw the curve of a whole month", Icons.ChartLine, ThemeColor.Chart1)
                {
                    Detail = "Mara Lind \u203a tide-month",
                    Time = "now",
                    IsRunning = true,
                    Changes = 8,
                    Steps = [new("A point for each hour", isDone: true), new("A band for the days of spring tide", isDone: true), new("Move labels that lie on each other"), new("Try it with a month of 28 days")],
                    Text = "The curve has a point for each hour now, and the days of spring tide have a band behind them. Still open: the labels at the end of the month lie on each other when the window is narrow.",
                    Items =
                    [
                        new Work("Review of the plan", Icons.Eye, ThemeColor.Chart4)
                        {
                            Time = "38 min",
                            Text = "Two findings. The band needs a color that is not the one of the warning, and the clock goes one hour back in October.",
                        },
                        new Work("Which library reads harmonic constants, and which one is still maintained?", Icons.Search, ThemeColor.Chart5)
                        {
                            Time = "56 min", IsStarred = true,
                            Steps = [new("Read a file with each of them", isDone: true), new("Look at the licenses", isDone: true)],
                            Text = "Three were tried. Only one of them reads the files of all 3,400 harbors, and its license fits.",
                        },
                        new Work("Labels that do not overlap", Icons.Tag, ThemeColor.Chart2)
                        {
                            Time = "1 h", Changes = 4,
                            Text = "A label moves up when the one before it is nearer than 40 pixels.",
                        },
                    ],
                },
                new Work("Harbor map", Icons.Compass, ThemeColor.Chart3)
                {
                    Detail = "Jon Aske \u203a harbor-map", Time = "2 h", Changes = 4,
                    Steps = [new("Find the way on the water", isDone: true), new("Show harbors that are closed in winter"), new("Ask before the place of the boat is used")],
                    Text = "The list is sorted by the way on the water, and not by the one of a bird.",
                },
                new Work("Warn before a storm surge", Icons.Warning, ThemeColor.CautionInk)
                {
                    Time = "yesterday", IsStarred = true,
                    Text = "A message comes six hours before, and once more when the forecast changes by more than 20 cm.",
                },
                new Work("Cuxhaven is 12 minutes late", Icons.Bug, ThemeColor.FaultInk)
                {
                    Time = "yesterday",
                    Steps = [new("Read the table of 2026", isDone: true), new("Compare ten days with the gauge")],
                    Text = "The table of the harbor was for the old lock. The new one is in the file of 2026.",
                },
                new Work("Show more\u2026 (3)", null, default)
                {
                    More =
                    [
                        new Work("A widget with the next high water", Icons.Clock, ThemeColor.Chart2)
                        {
                            Time = "Monday",
                            Text = "It is as small as an icon and shows the time and the height.",
                        },
                        new Work("Translate the months", Icons.Globe, ThemeColor.Chart3)
                        {
                            Time = "Monday",
                            Text = "All twelve are in the files of the languages.",
                        },
                        new Work("First version on a phone", Icons.Mobile, ThemeColor.Chart1)
                        {
                            Time = "3 Dec",
                            Text = "It starts in less than a second.",
                        },
                    ],
                }),
            Project("Chart Room", "Sea charts that can be written on, like the ones of paper.",
                new Work("Depth in feet and in meters", Icons.Swap, ThemeColor.Chart2)
                {
                    Time = "17 h", Changes = 3,
                    Steps = [new("A switch in the title", isDone: true), new("Round to half a foot")],
                    Text = "The unit belongs to the boat, not to the chart. A switch in the title changes it.",
                },
                new Work("Buoys blink in their rhythm", Icons.Sun, ThemeColor.Chart6)
                {
                    Detail = "Ines Duarte \u203a light-signs", Time = "yesterday", IsStarred = true,
                    Steps = [new("Read the rhythm from the chart", isDone: true), new("Fog signals")],
                    Text = "Each one has its own clock, so a whole bay does not blink at once.",
                },
                new Work("Print a chart on A3", Icons.Print, ThemeColor.Chart4)
                {
                    Time = "4 days",
                    Text = "The scale stays right, and the edge has the names of the next sheets.",
                }),
            Project("Crew List", "Who is on board, from when, and in which cabin.",
                new Work("Who sleeps where", Icons.Users, ThemeColor.Chart5)
                {
                    Time = "2 days",
                    Steps = [new("Cabins and their beds", isDone: true), new("Drop a name on a cabin"), new("Say when somebody has no bed"), new("Print the list")],
                    Text = "Each cabin takes the people that one drops on it.",
                },
                new Work("Passports that end soon", Icons.Calendar, ThemeColor.Chart6)
                {
                    Time = "5 days",
                    Steps = [new("Ask the crew for the dates")],
                    Text = "Six months before the last day, the name gets a sign.",
                }),
            Project("Signal Flags", "Write a word, and see it in flags.",
                new Work("All 40 flags as pictures", Icons.Flag, ThemeColor.Chart3)
                {
                    Time = "12 Dec",
                    Text = "They are drawn with lines, so they are sharp at each size.",
                }),
            Project("Weather Station", "What the instruments on the mast measure.",
                new Work("Wind of the last ten minutes", Icons.Gauge, ThemeColor.Chart1)
                {
                    Time = "20 Dec", Changes = 1,
                    Steps = [new("A needle for the mean", isDone: true), new("An arc for the gusts")],
                    Text = "The needle shows the mean, and a thin arc shows the gusts.",
                }),
        ]);
        foreach (var project in work)
        {
            SetParents(project);
        }

        return work;
    }

    /// <summary>Nothing of these tasks runs or is open any more. Projects stay as they are.</summary>
    public static void Finish(IReadOnlyList<Work> items)
    {
        foreach (var work in items.Where(static work => work.IsOpen))
        {
            (work.IsRunning, work.IsDone, work.Time) = (false, true, "done");
            foreach (var step in work.Steps)
            {
                step.IsDone = true;
            }
        }
    }

    /// <summary>Takes items out. When the open one goes, the one around it opens.</summary>
    public static void Delete(BindableList<Work> projects, IReadOnlyList<Work> items, State<Work> open)
    {
        foreach (var work in items)
        {
            (work.Parent?.Items ?? projects).Remove(work);
            for (var around = open.Value; around is not null; around = around.Parent)
            {
                if (around == work)
                {
                    open.Value = work.Parent ?? projects.FirstOrDefault() ?? work;
                    break;
                }
            }
        }
    }

    /// <summary>Creates what stands beside the tree: the task or the project that is open.</summary>
    public static Visual CreateView(State<Work> open) => new VStack(
        new TextBlock(() => open.Value.Parent?.Name ?? "Project") { Kind = TextKind.Overline, Color = ThemeColor.InkFaint, MaxLines = 1 },
        new TextBlock(() => open.Value.Name).Kind(TextKind.Title),
        new TextBlock(() => open.Value.Text).Kind(TextKind.BodyLarge).Color(ThemeColor.InkSoft),
        new WrapStack(
            new Lamp("In progress", LampState.Ok).IsVisible(() => open.Value.IsRunning),
            new HStack(new Icon(Icons.Branch).Color(ThemeColor.OkInk), new TextBlock(() => $"{open.Value.Changes} changes").Color(ThemeColor.OkInk)) { Spacing = 4 }
                .IsVisible(() => open.Value.Changes > 0),
            new HStack(new Icon(Icons.Checklist).Color(ThemeColor.AccentInk), new TextBlock(() => $"{open.Value.OpenSteps} open steps").Color(ThemeColor.AccentInk)) { Spacing = 4 }
                .IsVisible(() => open.Value.IsProject && open.Value.OpenSteps > 0),
            new TextBlock(() => open.Value.IsDone ? "Done" : $"Last work: {open.Value.Time}").Color(ThemeColor.InkFaint).IsVisible(() => !open.Value.IsProject))
        { Spacing = 16, LineSpacing = 4 },
        new ForEach<WorkStep, WorkStep>(() => open.Value.Steps, static step => step, static step => new CheckBox(step.Value.Name).IsOn(step.Value.Bind.IsDone), new VStack { Spacing = 6, Margin = new InsetsF64(0, 8) }),
        new WrapStack(
            new Button("Mark as done") { Kind = ButtonKind.Primary }.Click(() => Finish([open.Value])).IsVisible(() => open.Value.IsOpen),
            new Button(new HStack(new Icon(Icons.Star), new TextBlock("Star")) { Spacing = 6 }) { Name = "Star" }.IsChecked(() => open.Value.IsStarred).Click(() => open.Value.IsStarred ^= true)) { Spacing = 8, LineSpacing = 8 })
    { Spacing = 8, Padding = new InsetsF64(28, 20), MaxWidth = 620 };

    private static Work Project(string name, string text, params ReadOnlySpan<Work> items)
        => new(name, Icons.Folder, ThemeColor.InkSoft) { IsProject = true, Text = text, Items = new BindableList<Work>(items.ToArray()) };

    private static void SetParents(Work parent)
    {
        foreach (var work in parent.Items)
        {
            work.Parent = parent;
            SetParents(work);
        }
    }
}
