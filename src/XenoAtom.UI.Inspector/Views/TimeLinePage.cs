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
        Line = new TimeLine().Frames(() => session.Frames).SelectedFrame(() => session.SelectedFrame);
        Line.Clicked += Select;
        var history = new Computed<FrameHistory?>(() => session.Frames);
        Content = new DockLayout()
            .Top(CreateBar())
            .Center(new If(() => session.Frames is { Version: > 0 }, () => new DockLayout()
                .Top(new DockLayout()
                    .Left(new VStack(CreateLabel("UI thread"), CreateLabel("Window"), CreateLabel("GPU"), CreateLabel("Display")) { Padding = new InsetsF64(12, 0, 8, 0) })
                    .Center(Line)
                    .Padding(new InsetsF64(0, 0, 0, 8)))
                .Center(new Splitter(new ComputedVisual(() => history.Value is { } frames ? CreateGrid(frames) : null), new DockLayout().Center(FrameView.Create(session)).Padding(new InsetsF64(12, 8)))
                    { Share = .5 }.IsVertical(() => !isWide())), () => new TextBlock("The app has drawn nothing since you look. Move the pointer over its window.") { Color = ThemeColor.InkSoft, Margin = new InsetsF64(12) }) { KeepsContent = true });
    }

    public TimeLine Line { get; }

    /// <summary>Gets the grid of the window that is shown.</summary>
    public DataGrid<FrameRecord, long>? Grid { get; private set; }

    public Visual Content { get; }

    private static DockLayout CreateLabel(string text) => new DockLayout().Center(new TextBlock(text) { Kind = TextKind.Caption, Color = ThemeColor.InkSoft, Wrapping = Drawing.Text.TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center })
        .Height(() => TimeLine.RowHeight * Application.Current.Theme.TextScale);

    private WrapStack CreateBar()
    {
        var windows = new Computed<IReadOnlyList<WindowInfo>>(() => _session.State?.Windows ?? []);
        return new WrapStack(
            new ToggleButton("Newest").Name("Follow the newest frame").IsOn(() => Line.LastTime is null).OnToggled(_ => Line.LastTime = Line.LastTime is null ? Line.GetLastTime() : null),
            new ToggleButton("Only late").IsOn(_onlyLate),
            new ToggleButton("Record").Name("Record frames and changes").IsOn(() => _session.IsRecording).IsEnabled(() => _session.CanAsk).OnToggled(_ => _session.IsRecording = !_session.IsRecording).IsVisible(() => !_session.IsRecorded),
            new Button(new Icon(Icons.ZoomOut)) { IsTool = true, Name = "Show more time" }.Click(() => Line.Zoom(1 / 1.5, Line.Size.Width / 2)),
            new Button(new Icon(Icons.ZoomIn)) { IsTool = true, Name = "Show less time" }.Click(() => Line.Zoom(1.5, Line.Size.Width / 2)),
            new If(() => windows.Value.Count > 1, () => new Select<string?>(new Computed<string?>(() => _session.FramesWindow), window => $"Window {window}") { Name = "Window" }
                .Choices(() => [.. windows.Value.Select(static window => window.Window)]).OnChosen(e => _session.FramesWindow = e.Value)),
            new TextBlock(() => GetSummary()) { Color = ThemeColor.InkSoft, VerticalAlignment = VerticalAlignment.Center }) { Spacing = 8, LineSpacing = 6, Padding = new InsetsF64(12, 8) };
    }

    private string GetSummary()
    {
        if (_session.Frames is not { Version: > 0 } history)
        {
            return "";
        }

        var late = history.LateCount;
        return $"{history.Frames.Count.ToString("N0", CultureInfo.CurrentCulture)} frames, {(late == 0 ? "none" : late.ToString("N0", CultureInfo.CurrentCulture))} late{(history.HasLost ? ", some are missing" : "")}";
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
