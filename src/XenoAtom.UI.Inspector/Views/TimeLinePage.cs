// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>The time line, the same frames as rows, and the selected one.</summary>
internal sealed class TimeLinePage
{
    private readonly InspectorSession _session;
    private readonly State<bool> _onlyLate = new(false);

    /// <param name="session">The app.</param>
    /// <param name="isWide">Whether the rows and the selected frame have room beside each other.</param>
    public TimeLinePage(InspectorSession session, Func<bool> isWide)
    {
        _session = session;
        var hasAgents = new Computed<bool>(() => session.Frames is { } frames && session.Agents.Work.Any(work => work.Step.Window == frames.Window));
        Line = new TimeLine().Frames(() => session.Frames).SelectedFrame(() => session.SelectedFrame).Agents(() => session.Agents).HasAgents(() => hasAgents.Value);
        Line.Clicked += Select;
        var history = new Computed<FrameHistory?>(() => session.Frames);
        Content = new EdgeLayout()
            .Top(CreateNumbers(isWide))
            .Center(new If(() => session.Frames is { Version: > 0 }, () => new EdgeLayout()
                .Top(new FrameBars(Line) { Margin = new InsetsF64(12, 0) }.Frames(() => session.Frames))
                .Top(new EdgeLayout()
                    .Left(new VStack(CreateLabel("UI thread"), CreateLabel("Window"), CreateLabel("GPU"), CreateLabel("Display"), CreateLabel("Agents").IsVisible(hasAgents)) { Padding = new InsetsF64(12, 0, 8, 0) })
                    .Center(Line)
                    .Padding(new InsetsF64(0, 6, 12, 0)))
                .Top(CreateLegend(session))
                .Center(new Splitter(new ComputedVisual(() => history.Value is { } frames ? CreateGrid(frames) : null), new EdgeLayout().Center(FrameView.Create(session)).Padding(new InsetsF64(12, 8)))
                    { Share = .5 }.IsVertical(() => !isWide())), () => new TextBlock("The app has drawn nothing since you look. Move the pointer over its window.") { Color = ThemeColor.InkSoft, Margin = new InsetsF64(12) }) { KeepsContent = true });
    }

    public TimeLine Line { get; }

    /// <summary>Gets the grid of the window that is shown.</summary>
    public DataGrid<FrameRecord, long>? Grid { get; private set; }

    public Visual Content { get; }

    private static EdgeLayout CreateLabel(string text) => new EdgeLayout().Center(new TextBlock(text) { Kind = TextKind.Caption, Color = ThemeColor.InkSoft, Wrapping = Drawing.Text.TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center })
        .Height(() => TimeLine.RowHeight * Application.Current.Theme.TextScale);

    private WrapStack CreateBar()
    {
        var open = new Computed<IReadOnlyList<WindowInfo>>(() => _session.State?.Windows ?? []);
        var windows = new Computed<IReadOnlyList<string>>(() => _session.FrameWindows);
        return new WrapStack(
            new ToggleButton("Newest").Name("Follow the newest frame").IsOn(() => Line.LastTime is null).OnToggled(_ => Line.LastTime = Line.LastTime is null ? Line.GetLastTime() : null),
            new ToggleButton("Only late").IsOn(_onlyLate),
            new Button(new Icon(Icons.ZoomOut)) { IsTool = true, Name = "Show more time" }.Click(() => Line.Zoom(1 / 1.5, Line.Size.Width / 2)),
            new Button(new Icon(Icons.ZoomIn)) { IsTool = true, Name = "Show less time" }.Click(() => Line.Zoom(1.5, Line.Size.Width / 2)),
            new If(() => windows.Value.Count > 1, () => new Select<string?>(new Computed<string?>(() => _session.FramesWindow), window => open.Value.Any(other => other.Window == window) ? $"Window {window}" : $"Window {window}, closed") { Name = "Window" }
                .Choices(() => [.. windows.Value]).OnChosen(e => _session.FramesWindow = e.Value))) { Spacing = 8, LineSpacing = 6, VerticalAlignment = VerticalAlignment.Center };
    }

    /// <summary>What somebody wants to know first, in large numbers.</summary>
    private WrapStack CreateNumbers(Func<bool> isWide)
    {
        var numbers = new Computed<FrameNumbers?>(() => _session.Frames is { Version: > 0 } history ? FrameNumbers.Of(history.Frames) : null);
        var late = new Computed<bool>(() => _session.Frames is { Version: > 0, LateCount: > 0 });
        return new WrapStack(
            Tile("Frames", () => ThemeColor.Chart1, () => _session.Frames is { Version: > 0 } history ? history.Frames.Count.ToString("N0", CultureInfo.CurrentCulture) : "", () => _session.Frames is { HasLost: true } ? "some are missing" : ""),
            Tile("Late", () => late.Value ? ThemeColor.Fault : ThemeColor.Ok, () => _session.Frames is { Version: > 0 } history ? history.LateCount.ToString("N0", CultureInfo.CurrentCulture) : "", () => late.Value ? "" : "all in time"),
            Tile("UI thread", () => FrameSteps.Measure, () => Write(static all => all.UI), GetUnit),
            Tile("Window", () => FrameSteps.Draw, () => Write(static all => all.Window), GetUnit),
            Tile("GPU", () => FrameSteps.Gpu, () => Write(static all => all.Gpu), () => numbers.Value?.Gpu is null ? "" : GetUnit()),
            Tile("Input to display", () => FrameSteps.Handlers, () => Write(static all => all.Latency), () => numbers.Value?.Latency is null ? "" : GetUnit()),
            CreateBar()) { Spacing = 8, LineSpacing = 8, Padding = new InsetsF64(12, 10) };

        string GetUnit() => isWide() ? "ms, median" : "ms";

        string Write(Func<FrameNumbers, long?> get) => numbers.Value is not { } all ? "" : get(all) is { } time ? FrameSteps.GetMilliseconds(time).ToString("0.00", CultureInfo.CurrentCulture) : "–";

        static Tinted Tile(string name, Func<ThemeColor> color, Func<string> value, Func<string> unit) => new Tinted(new VStack(
            new TextBlock(name) { Kind = TextKind.BodySmall, Color = ThemeColor.InkSoft, Wrapping = Drawing.Text.TextWrapping.NoWrap },
            new HStack(
                new TextBlock(() => value()) { Kind = TextKind.Readout, Wrapping = Drawing.Text.TextWrapping.NoWrap },
                new TextBlock(() => unit()) { Kind = TextKind.BodySmall, Color = ThemeColor.InkSoft, Wrapping = Drawing.Text.TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Bottom }.IsVisible(() => unit().Length > 0)) { Spacing = 5 }), ThemeColor.Chart1, Tinted.Quiet)
        { Padding = new InsetsF64(12, 7) }.Color(color).MinWidth(() => 86 * Application.Current.Theme.TextScale).Tooltip($"Each time is the one in the middle of the last {FrameNumbers.Last} frames").IsVisible(() => value().Length > 0);
    }

    private static WrapStack CreateLegend(InspectorSession session)
    {
        var legend = new WrapStack { Spacing = 14, LineSpacing = 2, Padding = new InsetsF64(12, 6, 12, 10) };
        foreach (var (name, color) in FrameSteps.Legend)
        {
            legend.Add(new HStack(new Swatch(color) { VerticalAlignment = VerticalAlignment.Center }, new TextBlock(name) { Kind = TextKind.BodySmall, Color = ThemeColor.InkSoft }) { Spacing = 5 });
        }

        legend.Add(new ForEach<AgentInfo, int>(() => session.Agents.Workers, static agent => agent.Number, static agent => new HStack(
            new AgentDrop { VerticalAlignment = VerticalAlignment.Center }.Agent(() => agent.Value),
            new TextBlock(() => agent.Value.Name) { Kind = TextKind.BodySmall, Color = ThemeColor.InkSoft }) { Spacing = 5 }, new HStack { Spacing = 14 }));
        return legend;
    }

    private DataGrid<FrameRecord, long> CreateGrid(FrameHistory history)
    {
        var grid = new DataGrid<FrameRecord, long>(history.Frames, static frame => frame.Key)
        {
            Name = "Frames",
            ItemText = static frame => $"Scene {frame.Frame.Scene}",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            EmptyContent = () => new TextBlock(() => _onlyLate.Value ? "No frame was late" : "") { Color = ThemeColor.InkSoft },
            Columns =
            {
                new NumberColumn<FrameRecord, double>("Time", frame => (frame.Frame.End - history.Origin) / 1e6) { Format = "0.000", Unit = "s", Width = Track.Auto },
                new TextColumn<FrameRecord>("Reason", FrameSteps.GetReason) { Width = Track.Share(1).Min(90), Lamp = static frame => frame.IsLate ? LampState.Fault : LampState.Off },
                CreateColumn("UI thread", static frame => frame.UITime, 1),
                CreateColumn("Window", static frame => frame.Frame.Draw + frame.Frame.Present, 1),
                CreateColumn("GPU", static frame => frame.GpuTime, 2),
                CreateColumn("To display", static frame => frame.Latency, 3),
            },
        };
        grid.Bind.ItemFilter.BindTo(new Computed<Func<FrameRecord, bool>?>(() => _onlyLate.Value ? static frame => frame.IsLate : null));
        grid.OnSelectionChanged(_ =>
        {
            if (grid.Selection.Keys is { Count: 1 } keys)
            {
                _session.SelectFrame(keys.First());
                Line.Reveal(keys.First());
            }
        });
        return Grid = grid;
    }

    private static NumberColumn<FrameRecord, double> CreateColumn(string name, Func<FrameRecord, long?> get, int priority)
        => new(name, frame => FrameSteps.GetMilliseconds(get(frame) ?? 0)) { Format = "0.00", Unit = "ms", HasValue = frame => get(frame) is not null, Width = Track.Auto, Priority = priority };

    /// <summary>Selects a frame in the time line and in the rows.</summary>
    public void Select(long key)
    {
        _session.SelectFrame(key);
        Line.Reveal(key);
        if (Grid is { } grid)
        {
            grid.Selection.Set(key);
            if (grid.IndexOf(key) is >= 0 and var index)
            {
                grid.GoTo(index);
            }
        }
    }
}
