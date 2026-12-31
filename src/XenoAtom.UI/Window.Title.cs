// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI;

/// <summary>A window of an application, with a title bar and one visual that fills the rest.</summary>
/// <example>
/// <code>
/// new Window("Notes") { Width = 640, Height = 480, Content = new TextArea() }
/// </code>
/// </example>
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
    internal bool HasOwnFrame => FrameKind == WindowFrameKind.Content && ((Application?.Features ?? 0) & PlatformFeatures.WindowParts) != 0;

    /// <summary>Gets whether the system draws the title of this window.</summary>
    internal bool HasSystemTitle => FrameKind == WindowFrameKind.System || (FrameKind == WindowFrameKind.Content && !HasOwnFrame);

    private Visual? UntrackedContent => UntrackedChildren is [.., var last] && !ReferenceEquals(last, _titlePlace) ? last : null;

    /// <summary>Gets whether nobody else shows where the window ends. One that fills the display has no edge.</summary>
    private bool HasPlainEdge
        => HasOwnFrame && (Application!.Features & PlatformFeatures.PlainEdges) != 0 && (State & (WindowState.Maximized | WindowState.FullScreen)) == 0;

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

    /// <summary>Finds the size that the bar needs.</summary>
    private SizeF64 MeasureTitle(ArrangeContext context) => _titlePlace is { } title ? context.Measure(title, LayoutConstraints.Unbounded).Natural : default;
}
