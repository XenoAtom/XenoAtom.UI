// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI;

/// <summary>Something that floats at a visual until the user has done with it, such as a list or some settings.</summary>
/// <remarks>
/// <code>
/// var popup = new Popup(new VStack(volume, balance));
/// button.Click(() => popup.Open(button));
/// </code>
/// <para>
/// It stands above the content of the window. When it does not fit, it gets a window of its own. The visual that opens it is its owner: the popup has its theme and
/// closes when the owner goes away, is hidden or is scrolled out of sight. A popup that opens in another one closes with it.
/// </para>
/// </remarks>
public sealed class Popup
{
    /// <summary>The space between the popup and its owner, and how far it begins before the owner.</summary>
    internal const double Distance = 4;

    private readonly FloatPlate _plate;
    private readonly VStack _inner;
    private Layer? _layer;

    /// <summary>Initializes a new instance of the <see cref="Popup"/> class.</summary>
    /// <param name="content">What is in it. It stays in it while the popup is closed.</param>
    /// <exception cref="ArgumentNullException"><paramref name="content"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="content"/> is in a visual already.</exception>
    public Popup(Visual content)
    {
        ArgumentNullException.ThrowIfNull(content);
        Content = content;

        // Where the popup has no window of its own, a small window can have less room than the content needs.
        _inner = new VStack(content) { Padding = new InsetsF64(12) };
        _plate = new FloatPlate(new ScrollViewer(_inner));
    }

    /// <summary>Called when the popup has closed, whatever the reason was.</summary>
    public event EventHandler? Closed;

    /// <summary>Gets what is in it.</summary>
    public Visual Content { get; }

    /// <summary>Gets or sets the space between the edge and the content. By default 12.</summary>
    public InsetsF64 Padding
    {
        get => _inner.Padding;
        init => _inner.Padding = value;
    }

    /// <summary>Gets the side of the owner on which it opens. When there is no room, it is the other one.</summary>
    public PopupSide Side { get; init; }

    /// <summary>
    /// Gets whether a press outside of it, Escape, and work in another window close it. By default <see langword="true"/>. The press does nothing else. A dialog
    /// closes the popup in each case.
    /// </summary>
    public bool IsDismissedOutside { get; init; } = true;

    /// <summary>Gets whether the keyboard goes to the first control in it, and comes back when it closes. By default <see langword="true"/>.</summary>
    public bool TakesKeyboard { get; init; } = true;

    /// <summary>Gets what it is for its owner. A control whose list or panel it is takes the keys that nothing in it uses away from what is behind.</summary>
    internal FloatKind Kind { get; init; } = FloatKind.Popup;

    /// <summary>Gets what says whether its owner still has a use for it, or <see langword="null"/>. Otherwise it closes, such as the list of a control that was disabled.</summary>
    internal Func<bool>? HasReason { get; init; }

    /// <summary>Gets whether it is open.</summary>
    public bool IsOpen => _layer?.IsOpen == true;

    /// <summary>Opens the popup at a visual. One that is open there stays, and one that is open at another visual closes first.</summary>
    /// <param name="owner">The visual. While nobody can see it, nothing opens.</param>
    /// <exception cref="ArgumentNullException"><paramref name="owner"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The owner is not in a window, or this is not the UI thread.</exception>
    public void Open(Visual owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (IsOpen)
        {
            if (ReferenceEquals(_layer!.Anchor, owner))
            {
                return;
            }

            Close();
            if (IsOpen)
            {
                // Who has heard that it closes has opened it somewhere else.
                return;
            }
        }

        try
        {
            Layer.OpenFloat(Kind, _plate, owner, new FloatPlace(owner, Side, new InsetsF64(Distance)), IsDismissedOutside, layer =>
            {
                _layer = layer;
                layer.HasReason = HasReason;
                layer.Closed += _ =>
                {
                    // It knows its window, which this must not keep.
                    _layer = null;
                    Closed?.Invoke(this, EventArgs.Empty);
                };
            });
        }
        catch when (!IsOpen)
        {
            _layer = null;
            throw;
        }

        if (TakesKeyboard && IsOpen)
        {
            owner.SystemWindow?.FocusIn(_layer!);
        }
    }

    /// <summary>Closes the popup, and those that were opened in it. It does nothing when it is closed.</summary>
    /// <exception cref="InvalidOperationException">This is not the UI thread.</exception>
    public void Close() => _layer?.Close();
}
