// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI;

public partial class Window
{
    /// <summary>
    /// Gets or sets whether this is a small window with tools for its <see cref="Owner"/>, such as colors or layers. It has a lower title without the buttons that put it away or let it fill the
    /// display, and it is not in the list of windows of the system. Set it before the window opens.
    /// </summary>
    /// <remarks>Without an owner it is above nothing. With one, it stays above it, is hidden with it, and closes with it.</remarks>
    /// <exception cref="InvalidOperationException">The window is open.</exception>
    public bool IsTool
    {
        get;
        set
        {
            VerifyIsClosed();
            field = value;
        }
    }

    /// <summary>
    /// Gets or sets whether the user can change the size of the window. By default <see langword="true"/>. With <see langword="false"/> it has the size with which it opens or that
    /// <see cref="Resize(SizeF64)"/> gives it. <see cref="SizeToContent"/> is for one that is as large as its content.
    /// </summary>
    [Bindable, System.ComponentModel.DefaultValue(true)]
    public partial bool CanResize { get; set; } = true;

    /// <summary>
    /// Gets or sets whether a drag of the content moves the window, such as for one without a title. What uses a drag itself keeps it: a button, a field, a text that can be selected, a scroll bar. A window with <see cref="WindowFrameKind.System"/> has the title of the system for this.
    /// </summary>
    [Bindable]
    public partial bool IsMovedByContent { get; set; }

    // What the last request saw.
    private bool _wasMovedByContent;

    [Bindable]
    private partial bool StaysOnTop { get; set; }

    /// <summary>
    /// Gets or sets whether the window stays above all others, such as a small player. In a <see cref="Controls.WindowArea"/> it stays above the others in the area. It can change while the window is
    /// open. Wayland has no way for this, and there the window is as the others.
    /// </summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool IsAlwaysOnTop
    {
        get => StaysOnTop;
        set
        {
            VerifyAccess();
            if (value != Bind.StaysOnTop.Peek())
            {
                StaysOnTop = value;
                _place?.OnLevelChanged();
            }
        }
    }

    /// <summary>
    /// Gets or sets whether what is behind the window is seen where it draws nothing, so that its content can have round corners or another shape. Set it before the window opens. It is for a window
    /// with <see cref="WindowFrameKind.None"/>: a frame has a shape of its own.
    /// </summary>
    /// <remarks>
    /// Where the system cannot show what is behind a window, such as X11 without a compositor, the <see cref="Background"/> is there. The content then stands on a rectangle in this color, so choose
    /// one that looks right too. In a <see cref="Controls.WindowArea"/> it always works. The pointer finds the window in all of its rectangle.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The window is open.</exception>
    public bool IsTransparent
    {
        get;
        set
        {
            VerifyIsClosed();
            field = value;
        }
    }

    /// <summary>Gets or sets the visual beside which the window opens, until it has its place.</summary>
    internal Visual? Beside { get; set; }

    /// <summary>Gets or sets the window of the system in which this one was seen until now, and where. It is there on the way from one place to the next.</summary>
    internal (WindowView View, RectF64 Place)? Seen { get; [MethodImpl(MethodImplOptions.NoInlining)] set; } // Not inlined: see FieldHelper

    /// <summary>Gets the place for a tool: beside its owner when there is room, so that it covers nothing of it.</summary>
    internal static PopupPlacement GetPlaceOfTool(RectF64 owner, bool isRightToLeft)
        => new(new RectF64(owner.Left - 8, owner.Top, owner.Right + 8, owner.Bottom), PopupSide.Right, PopupChanges.Flip | PopupChanges.Slide) { IsRightToLeft = isRightToLeft };

    /// <summary>Gets where the window wants to open: beside a visual, or in the middle of its owner.</summary>
    /// <param name="origin">The corner from which the place counts, in the window of the system.</param>
    internal PopupPlacement TakeStart(PointF64 origin)
    {
        if (Beside is not { SystemWindow: not null } beside)
        {
            return default;
        }

        Beside = null;
        var place = beside.GetPositionInWindow();
        return new PopupPlacement(new RectF64(new PointF64(place.X - origin.X, place.Y - origin.Y), beside.Size), PopupSide.Right, PopupChanges.Flip | PopupChanges.Slide) { IsRightToLeft = beside.IsRightToLeft };
    }
}
