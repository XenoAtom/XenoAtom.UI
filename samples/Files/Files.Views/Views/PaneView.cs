// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace Files.Views;

/// <summary>An open folder with its head, its files, and what somebody can do with the selected ones.</summary>
internal sealed class PaneView : IDisposable
{
    // Below, the head is small from the start. In units with texts of 100 %.
    private const double LowHeight = 520;

    private readonly Action<FileEntry, bool> _open;
    private readonly State<bool> _isScrolled = new(false);
    private readonly Run[] _followers;

    /// <summary>Initializes a new instance of the <see cref="PaneView"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="pane">The folder.</param>
    /// <param name="actions">What somebody can do.</param>
    /// <param name="open">Opens a file or a folder, and says whether apart from what is open.</param>
    /// <param name="activate">Says that the keys work here from now on.</param>
    /// <param name="hasPreview">Whether the preview is there, which has the actions for one file.</param>
    /// <param name="isJoined">Whether the open tab is just above the first corner.</param>
    /// <param name="isActive">Whether this is the one of two panes in which the keys work, or <see langword="null"/> when there is only one.</param>
    public PaneView(FilesContext context, FolderPane pane, FileActions actions, Action<FileEntry, bool> open, Action activate, Func<bool> hasPreview, Func<bool> isJoined, Func<bool?> isActive)
    {
        (Pane, _open) = (pane, open);
        List = new FilesList(context, pane, open, (entry, name) => actions.RenameFile(pane.View, entry, name), () => Visual!.Size.Width >= 700 * context.TextScale) { TryAgain = context.Session.RefreshAll, NewFolder = actions.NewFolder };
        Head = new FolderHead(context, pane, actions.NewFolder, () => Visual!.Size.Width, () => _isScrolled.Value || Visual!.Size.Height < LowHeight * context.TextScale, isJoined, isActive);
        var selected = new Computed<int>(() => pane.View.GetSelected().Count);
        var hasBar = new Computed<bool>(() => selected.Value > 1 || (selected.Value == 1 && !hasPreview()));
        Visual = new Plate(new Grid { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }.Columns(Track.Share(1)).Rows(Track.Auto, Track.Share(1), Track.Auto)
            .Cell(0, 0, Head.Visual)
            .Cell(1, 0, List.Visual)
            .Cell(2, 0, new If(hasBar, () => CreateBar(context, actions, hasPreview)) { HorizontalAlignment = HorizontalAlignment.Center })) { Padding = default, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        Visual.PreviewPointerPressed += (Visual _, ref PointerEvent _) => activate();
        Visual.PreviewKeyDown += (Visual _, ref KeyEvent _) => activate();
        actions.Attach(this);
        _followers = [
            new Follower<Visual>(() => List.Current, list => Head.Search.Results = list).Start(),
            new Follower<bool>(() => hasBar.Value, _ => ShowCurrent()).Start(),
            new Follower<(double Offset, double Title)>(() => (List.Current.ScrollPart.Offset.Y, Head.TitleRoom), state => FollowScroll(state.Offset, state.Title)).Start(),
        ];
    }

    /// <summary>Gets the folder.</summary>
    public FolderPane Pane { get; }

    /// <summary>Gets the files.</summary>
    public FilesList List { get; }

    /// <summary>Gets the head.</summary>
    public FolderHead Head { get; }

    /// <summary>Gets or sets whether nobody has worked in it.</summary>
    public bool IsNew { get; set; } = true;

    /// <summary>Gets the visual.</summary>
    public Visual Visual { get; }

    /// <summary>Follows nothing any more, because the tab or the second folder is closed.</summary>
    public void Dispose()
    {
        foreach (var follower in _followers)
        {
            follower.Dispose();
        }

        List.Dispose();
        Head.Dispose();
    }

    /// <summary>Opens a file as somebody does who presses it twice.</summary>
    public void Open(FileEntry entry, bool isApart) => _open(entry, isApart);

    /// <summary>While somebody reads further down, the head gives its room to the files. The list goes back by the same way, so no file moves on the screen.</summary>
    private void FollowScroll(double offset, double title)
    {
        if (offset <= 0)
        {
            _isScrolled.Value = false;
        }
        else if (!_isScrolled.Peek() && title > 0 && offset > title)
        {
            _isScrolled.Value = true;
            var scroll = List.Current.ScrollPart;
            scroll.Offset = new PointF64(scroll.Offset.X, offset - title);
        }
    }

    /// <summary>The bar takes room from the list, often just where somebody has pressed a file.</summary>
    private void ShowCurrent()
    {
        var list = List.Current;
        if (list.TryGetCurrent(out var entry) && list.IndexOf(entry.Id) is >= 0 and var index)
        {
            list.ScrollTo(index, Motion.None);
        }
    }

    private Visual CreateBar(FilesContext context, FileActions actions, Func<bool> hasPreview)
    {
        var view = Pane.View;
        var selected = new Computed<(int Count, long Size)>(() =>
        {
            var entries = view.GetSelected();
            return (entries.Count, entries.Sum(static entry => entry.IsFolder ? 0 : entry.Size));
        });
        var hasRoom = new Computed<bool>(() => Visual.Size.Width >= 640 * context.TextScale);
        var none = new Command("Select nothing", view.Selection.Clear) { Icon = Icons.Close };

        Visual Act(Command command) => new If(hasRoom, () => new Button(command), () => Button.IconOnly(command));
        return new SelectionPlate(new DockLayout()
            .Left(new Drawing(context, new SizeF64(20, 20), static (draw, place) => draw.DrawChip(place, ThemeColor.Accent, Icons.Check)) { Margin = new InsetsF64(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center })
            .Right(new HStack(Button.IconOnly(context.Preview).IsVisible(() => !hasPreview()), Act(actions.Copy), Act(actions.Rename), Act(actions.Delete), Button.IconOnly(none).Kind(ButtonKind.Quiet)) { Spacing = 6, Margin = new InsetsF64(18, 0, 0, 0) })
            .Center(new HStack(
                new TextBlock(() => $"{selected.Value.Count:N0} selected") { Kind = TextKind.LabelStrong, MaxLines = 1 },
                new TextBlock(() => $"{(selected.Value.Size > 0 ? FileTexts.GetSize(selected.Value.Size) : "")}") { Kind = TextKind.Caption, Color = ThemeColor.InkFaint, MaxLines = 1 }.IsVisible(hasRoom)) { Spacing = 9, VerticalAlignment = VerticalAlignment.Center }))
        { Margin = new InsetsF64(12, 6, 12, 10), HorizontalAlignment = HorizontalAlignment.Center };
    }

    /// <summary>A plate that stands above the others.</summary>
    private sealed class SelectionPlate : Visual
    {
        private readonly Visual _content;

        public SelectionPlate(Visual content)
        {
            AddChild(_content = content);
            Name = "Selected";
        }

        protected override SizeHints OnMeasure(MeasureContext context)
        {
            var hints = context.Measure(_content, context.Constraints.Deflate(new InsetsF64(14, 8)));
            return hints with { Min = Add(hints.Min), Natural = Add(hints.Natural), Max = new SizeF64(double.PositiveInfinity, double.PositiveInfinity), Baseline = null };

            static SizeF64 Add(SizeF64 size) => new(size.Width + 28, size.Height + 16);
        }

        protected override void OnArrange(ArrangeContext context) => context.Arrange(_content, context.Bounds.Deflate(new InsetsF64(14, 8)), HorizontalAlignment.Stretch, VerticalAlignment.Center);

        protected override void OnRender(DrawContext context)
        {
            context.Surface(context.Bounds, 12, ThemeColor.Float, Relief.Float);
            context.Draw(_content);
        }
    }
}
