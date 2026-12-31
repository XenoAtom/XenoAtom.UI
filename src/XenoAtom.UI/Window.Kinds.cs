// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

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
    /// Gets or sets whether a drag of the content moves the window, such as for one without a title. What uses a drag itself keeps it: a button, a field, a text that can be selected, a scroll bar.
    /// </summary>
    [Bindable]
    public partial bool IsMovedByContent { get; set; }

    [Bindable]
    private partial bool StaysOnTop { get; set; }

    /// <summary>
    /// Gets or sets whether the window stays above all others, such as a small player. In a <see cref="Controls.WindowArea"/> it stays above the others in the area. It can change while the window is
    /// open. A window system without <see cref="PlatformFeatures"/> for this shows the window as the others.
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
}
