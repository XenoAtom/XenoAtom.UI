// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI;

public partial class Window
{
    // The first visual in the window, with the bar in it. It hides the bar where the system draws the title, and what the app has set on its bar stays.
    private PartFrame? _titlePlace;

    // Whether the application has chosen the bar, or that there is none.
    private bool _hasOwnTitleBar;

    /// <summary>
    /// Gets or sets the title at the upper edge. When the application does not set one, the window makes a <see cref="Controls.TitleBar"/> when it opens, with the
    /// <see cref="Title"/>, the <see cref="Icon"/> and the buttons of the window. Set <see langword="null"/> when the <see cref="Content"/> has a title of its own, see
    /// <see cref="Visual.WindowPart"/>.
    /// </summary>
    /// <remarks>
    /// <code>
    /// new Window("Letters") { TitleBar = new TitleBar { Subtitle = "Inbox", Content = search }, Content = letters }
    /// </code>
    /// <para>
    /// Where the system draws the title, because of <see cref="FrameKind"/> or because the window system cannot leave it to the application, there is no second one. A bar
    /// with <see cref="Controls.TitleBar.Content"/> is still there then, without its title and buttons, so that nobody loses the controls on it.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">The bar is in another visual already.</exception>
    public TitleBar? TitleBar
    {
        get
        {
            _ = Children;
            return (TitleBar?)_titlePlace?.Content;
        }
        set
        {
            VerifyAccess();
            SetTitleBar(value);
            _hasOwnTitleBar = true;
        }
    }

    /// <summary>Gets whether the application draws the title and the edges, and the window system can leave them to it.</summary>
    internal bool HasOwnFrame => NativeParent is null && (_place is not null ? FrameKind != WindowFrameKind.None : FrameKind == WindowFrameKind.Content && ((Application?.Features ?? 0) & PlatformFeatures.WindowParts) != 0);

    /// <summary>Gets whether the system draws the title of this window.</summary>
    internal bool HasSystemTitle => NativeParent is null && _place is null && (FrameKind == WindowFrameKind.System || (FrameKind == WindowFrameKind.Content && !HasOwnFrame));

    /// <summary>Gets whether the user can put the window away. One that belongs to another one goes with it.</summary>
    internal bool CanMinimize => _owner is null && !IsTool;

    /// <summary>Gets whether the window can fill the display: not one with a size of its own or with a limit.</summary>
    internal bool CanMaximize => CanResize && !IsTool && !SizeToContent && !HasLargestSize;

    private Visual? UntrackedContent => IndexOfContent is var index && index < UntrackedChildren.Length && UntrackedChildren[index] is var child && !ReferenceEquals(child, _over) ? child : null;

    private int IndexOfContent => _titlePlace is null ? 0 : 1;

    /// <summary>Gets whether nobody else shows where the window ends. One that fills the display has no edge.</summary>
    private bool HasPlainEdge
        => _place is null && HasOwnFrame && (Application!.Features & PlatformFeatures.PlainEdges) != 0 && (State & (WindowState.Maximized | WindowState.FullScreen)) == 0;

    /// <summary>Gives the window its bar when the application has said nothing about it. The kind of the frame can be another one than when it was open before.</summary>
    private void MakeTitleBar()
    {
        if (!_hasOwnTitleBar)
        {
            SetTitleBar(HasOwnFrame ? (TitleBar?)_titlePlace?.Content ?? new TitleBar() : null);
        }
    }

    private void SetTitleBar(TitleBar? bar)
    {
        if (ReferenceEquals(bar, _titlePlace?.Content))
        {
            return;
        }

        // When the bar is somewhere else already, this throws, and nothing has changed.
        var place = bar is null ? null : new PartFrame { Content = bar };
        if (_titlePlace is { } old)
        {
            // Code of the app runs while the old bar leaves. The bar that it chooses then stays.
            _titlePlace = null;
            RemoveChild(old);
            old.Content = null;
            if (_titlePlace is not null)
            {
                place?.Content = null;
                return;
            }
        }

        if (place is not null)
        {
            place.IsVisible(() => bar!.IsNeeded);
            _titlePlace = place;
            InsertChild(0, place);
        }
    }

    /// <summary>Answers the area: how large the content wants to be, within the limits of the app. Only one with <see cref="SizeToContent"/> is asked.</summary>
    internal SizeHints MeasureInner(MeasureContext context)
    {
        if (_place is null || !SizeToContent)
        {
            return new SizeHints(_place is null ? Size : default);
        }

        var (min, max) = (LeastSize, LargestSize);
        var room = SizeF64.Min(new SizeF64(context.Constraints.MaxWidth, context.Constraints.MaxHeight), new SizeF64(max.Width > 0 ? max.Width : double.PositiveInfinity, max.Height > 0 ? max.Height : double.PositiveInfinity));
        var title = _titlePlace is { } bar ? context.Measure(bar, LayoutConstraints.Unbounded).Natural : default;
        var natural = UntrackedContent is { } content ? context.Measure(content, new LayoutConstraints(room.Width, Math.Max(0, room.Height - title.Height))).Natural : default;
        return new SizeHints(context.RoundUp(LimitSize(new SizeF64(Math.Max(natural.Width, title.Width), natural.Height + title.Height))));
    }

    /// <summary>Finds the size that the bar needs.</summary>
    private SizeF64 MeasureTitle(ArrangeContext context) => _titlePlace is { } title ? context.Measure(title, LayoutConstraints.Unbounded).Natural : default;
}
