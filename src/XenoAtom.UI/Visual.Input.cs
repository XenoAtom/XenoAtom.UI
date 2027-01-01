// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using DefaultValueAttribute = System.ComponentModel.DefaultValueAttribute;

namespace XenoAtom.UI;

public partial class Visual
{
    /// <summary>
    /// Gets or sets whether this visual can be used. When a visual around it cannot, this one cannot either: ask
    /// <see cref="IsEffectivelyEnabled"/> to know.
    /// </summary>
    [Bindable, DefaultValue(true)]
    public partial bool IsEnabled { get; set; }

    /// <summary>Gets whether this visual and all around it can be used. Draw with it, and not with <see cref="IsEnabled"/>.</summary>
    public bool IsEffectivelyEnabled
    {
        get
        {
            for (var visual = this; visual is not null; visual = visual.Parent)
            {
                if (!visual.IsEnabled)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>Gets whether the pointer is over this visual, or over one in it.</summary>
    [Bindable]
    public partial bool IsHovered { get; internal set; }

    /// <summary>Gets whether this visual has the keyboard.</summary>
    [Bindable]
    public partial bool IsFocused { get; internal set; }

    /// <summary>
    /// Gets whether the pointer always finds this visual. By default <see langword="false"/>: then the pointer finds it only while it has a <see cref="Cursor"/>, a
    /// tooltip or a handler for the pointer or a context menu, and the one behind gets the pointer otherwise.
    /// </summary>
    protected internal virtual bool IsPointerTarget => false;

    /// <summary>
    /// Gets the radius of the corners in which the pointer finds what is behind this visual, such as half the height for a round button. By default 0. A run that
    /// draws reads it, so it can come from a bindable property.
    /// </summary>
    protected internal virtual double PointerRadius => 0;

    /// <summary>
    /// Gets where the pointer finds this visual when it is not one rectangle, such as a link that goes on in the next line, from the corner of the visual. By default there are none, and it is
    /// found in its bounds.
    /// </summary>
    internal virtual PooledBuffer<RectF64> GetPointerPlaces(out int count)
    {
        count = 0;
        return default;
    }

    /// <summary>
    /// Gets what this visual is for the window system, in a window whose <see cref="Window.FrameKind"/> is <see cref="WindowFrameKind.Content"/>. The user moves the
    /// window at a <see cref="Hosting.WindowPart.Title"/>. It counts only where <see cref="IsPointerTarget"/> is <see langword="true"/>. By default
    /// <see cref="Hosting.WindowPart.Content"/>.
    /// </summary>
    protected internal virtual WindowPart? WindowPart => Hosting.WindowPart.Content;

    /// <summary>Gets whether a text quotes a secret of this visual that <see cref="Describe"/> does not tell. A run that asks hears when the secret changes.</summary>
    internal virtual bool IsQuotedIn(string text) => false;

    /// <summary>Gets whether a part of this visual shows a secret now, although the part itself does not know it.</summary>
    internal virtual bool IsSecretPart(Visual part) => false;

    /// <summary>Gets whether this visual can have the keyboard. By default <see langword="false"/>.</summary>
    protected internal virtual bool IsFocusable => false;

    /// <summary>Gets whether Tab, the arrows and a dialog that opens can give the keyboard to this visual. Otherwise only a click or the app does.</summary>
    internal virtual bool IsFocusStop => true;

    /// <summary>Gets whether this visual gets the keyboard back when something in it goes that has it, and not a neighbor.</summary>
    internal virtual bool KeepsFocus => false;

    /// <summary>Gets whether Tab goes to the controls in this visual. In a list it goes only to those of the current row.</summary>
    internal virtual bool HasTabStops => true;

    /// <summary>Gets the visual in this one that gets the keyboard before the first one does, or <see langword="null"/>. It can come with the next frame only.</summary>
    internal virtual Visual? WantedFocus => null;

    /// <summary>Gets the visual that gets the keyboard when this one has lost its place in the window, or <see langword="null"/> for the next one to which Tab goes.</summary>
    internal virtual Visual? FocusHeir => null;

    /// <summary>Gets whether a press gives the keyboard to this visual. Otherwise it stays where it is.</summary>
    internal virtual bool IsFocusedByPress => true;

    /// <summary>
    /// Gets whether this visual takes the text that the user types, such as a field. Then a letter is no shortcut, and Escape takes the keyboard away from it. By default
    /// <see langword="false"/>.
    /// </summary>
    protected internal virtual bool IsTextTarget => false;

    /// <summary>Gets whether this visual currently accepts typed text characters (for example, <see langword="false"/> for a read-only text field).</summary>
    internal virtual bool CanAcceptText => IsTextTarget;

    /// <summary>Says where a text goes that the user writes. The visual with the keyboard is asked after each frame.</summary>
    /// <returns>The place in the window and what the text is, or <see langword="null"/> when this visual takes no text now.</returns>
    /// <remarks>By default a visual takes no text, and the system shows no keyboard and no input method for it.</remarks>
    protected internal virtual TextInputRequest? GetTextInput() => null;

    /// <summary>
    /// Ends the text in work of an input method without a result, for example when the user presses somewhere else in the text. <see cref="OnTextInput"/> gets
    /// <see cref="TextInputEventKind.Cancel"/>. Nothing happens when there is none.
    /// </summary>
    protected void CancelComposition()
    {
        if (SystemWindow is { } window && ReferenceEquals(window.FocusedVisual, this))
        {
            window.EndComposition();
        }
    }

    /// <summary>
    /// Gets the number by which a scene and the outside know this visual, or 0 before it was in a window. It is unique in the application, and the visual
    /// keeps it.
    /// </summary>
    internal int Number { get; set; }

    /// <summary>
    /// Gets whether this visual uses the wheel itself, such as a drawing that becomes larger. By default <see langword="false"/>: then a
    /// <see cref="Controls.ScrollViewer"/> around it scrolls, and <see cref="OnPointerScrolled"/> is not called.
    /// </summary>
    protected internal virtual bool IsScrollTarget => false;

    /// <summary>
    /// Gets the directions in which a finger moves this visual, or something in it, such as the thumb of a slider. By default none: then a
    /// <see cref="Controls.ScrollViewer"/> around it scrolls, and <see cref="OnPointerCanceled"/> ends the press.
    /// </summary>
    protected internal virtual DragDirections TouchDrag => DragDirections.None;

    /// <summary>Gets whether the user does something else in this visual with a button held, such as selecting text. Then a drag of the application does not begin there.</summary>
    internal virtual bool UsesDrag => IsTextTarget || TouchDrag != DragDirections.None;

    /// <summary>Gets what selects in the texts of this visual, or <see langword="null"/> when nobody can.</summary>
    internal virtual Controls.TextSelector? TextSelector => null;

    /// <summary>Finds the picture of the pointer for a place in this visual when nobody has set <see cref="Cursor"/> there.</summary>
    /// <param name="hovered">What is under the pointer, or who has it while a button is down.</param>
    /// <param name="position">The place of the pointer in the window.</param>
    internal virtual CursorShape? FindCursor(Visual hovered, PointF64 position) => null;

    /// <summary>Gets whether <see cref="BringIntoView"/> can move what is in this visual.</summary>
    internal virtual bool CanBringIntoView => false;

    /// <summary>Moves what is in this visual so that a part of it is seen. A canvas does this. A scroll viewer has its own way.</summary>
    /// <param name="part">The part, from the corner of this visual.</param>
    /// <returns>How far it has moved.</returns>
    internal virtual SizeF64 BringIntoView(RectF64 part) => default;

    /// <summary>Gives the keyboard to this visual.</summary>
    /// <returns>Whether it has the keyboard now. It cannot when it is not in a window, not enabled or not made for it.</returns>
    public bool Focus()
    {
        if (SystemWindow is not { } window || !window.SetFocus(this))
        {
            return false;
        }

        ScrollIntoView();
        return true;
    }

    /// <summary>
    /// Gives the keyboard to this visual, or else to the first one in it that Tab would reach. This is for what has several controls, such as a <see cref="Controls.Field"/> or a
    /// page that is shown. A visual with a <see cref="FocusScope"/> gives it to the control that had it last.
    /// </summary>
    /// <returns>Whether one of them has the keyboard now. None can when this visual is not in a window or not visible, and before the next frame when a structure in it has no content yet.</returns>
    public bool FocusFirst() => SystemWindow?.FocusFirst(this) == true;

    /// <summary>
    /// Gets all events of the pointer until its button is released, also those outside of this visual, and takes them from the visual that has them. Who sets
    /// <see cref="PointerEvent.IsHandled"/> in <see cref="OnPointerPressed"/> has them already. This is for a visual that finds out later that the user means it, such as one that
    /// scrolls. It does nothing while no button is down.
    /// </summary>
    /// <exception cref="InvalidOperationException">The visual is not in a window.</exception>
    protected void CapturePointer()
        => (SystemWindow ?? throw new InvalidOperationException($"{this} is not in a window.")).Capture(this);

    /// <summary>Called when a button of the pointer goes down over this visual, or over one in it that has not handled it.</summary>
    /// <param name="e">The event. Who handles it gets all events of the pointer until the button goes up.</param>
    protected internal virtual void OnPointerPressed(ref PointerEvent e)
    {
    }

    /// <summary>Called when the pointer moves over this visual, or anywhere while it has <see cref="CapturePointer">captured</see> the pointer.</summary>
    /// <param name="e">The event.</param>
    protected internal virtual void OnPointerMoved(ref PointerEvent e)
    {
    }

    /// <summary>Called when a button of the pointer goes up.</summary>
    /// <param name="e">The event.</param>
    protected internal virtual void OnPointerReleased(ref PointerEvent e)
    {
    }

    /// <summary>Called when a wheel is turned or fingers scroll while the pointer is over this visual, or over one in it that has not handled it.</summary>
    /// <param name="e">The event, with <see cref="PointerEvent.Scroll"/>.</param>
    protected internal virtual void OnPointerScrolled(ref PointerEvent e)
    {
    }

    /// <summary>
    /// Called when the left button, a finger or a pen has gone down and up at this visual, or at one in it that has not used that. A visual that uses the release gets no
    /// click.
    /// </summary>
    /// <param name="e">The event, with <see cref="PointerEvent.ClickCount"/>.</param>
    protected internal virtual void OnPointerClicked(ref PointerEvent e)
    {
    }

    /// <summary>Called when the pointer has come over this visual or over one in it.</summary>
    internal virtual void OnPointerEntered()
    {
    }

    /// <summary>Called when the pointer is no longer over this visual or over one in it.</summary>
    internal virtual void OnPointerLeft()
    {
    }

    /// <summary>
    /// Called instead of <see cref="OnPointerReleased"/> when the button will not go up for this visual, which holds the pointer: it leaves the window, is
    /// hidden or disabled, another visual takes the pointer, or the system does.
    /// </summary>
    protected internal virtual void OnPointerCanceled()
    {
    }

    /// <summary>Gets whether the keyboard is nowhere after Escape when nobody uses this key, so that the next Tab goes on from here. It is so for a text, in which Tab can write.</summary>
    internal virtual bool IsLeftWithEscape => IsTextTarget;

    /// <summary>
    /// Called from the outside to the inside before <see cref="OnKeyDown"/>, and after the handlers of <see cref="PreviewKeyDown"/>. A grid takes the keys here that end the edit of a cell, before the
    /// field in the cell gets them.
    /// </summary>
    internal virtual void OnPreviewKey(ref KeyEvent e)
    {
    }

    /// <summary>Called when a key goes down while this visual, or one in it that has not handled the key, has the keyboard.</summary>
    /// <param name="e">The event.</param>
    protected internal virtual void OnKeyDown(ref KeyEvent e)
    {
    }

    /// <summary>Called when a key goes up.</summary>
    /// <param name="e">The event.</param>
    protected internal virtual void OnKeyUp(ref KeyEvent e)
    {
    }

    /// <summary>
    /// Called instead of <see cref="OnKeyUp"/> while this visual is not enabled, and when a key that it has got has moved the keyboard to another visual. What a key
    /// has begun, such as the press of a button, ends without a result.
    /// </summary>
    protected internal virtual void OnKeyCanceled()
    {
    }

    /// <summary>Called when the keyboard or an input method writes a text while this visual has the keyboard.</summary>
    /// <param name="e">The text.</param>
    protected internal virtual void OnTextInput(in TextInputEvent e)
    {
    }

    /// <summary>Called when this visual has lost the keyboard.</summary>
    protected internal virtual void OnFocusLost()
    {
    }

    /// <summary>Called after a visual in this one, or in a menu of it, has lost the keyboard.</summary>
    /// <param name="next">What has it now, or <see langword="null"/>. It can be in this visual too.</param>
    internal virtual void OnFocusLeft(Visual? next)
    {
    }

    /// <summary>Called after this visual has got the keyboard. A field gets its commands then.</summary>
    protected internal virtual void OnFocusGot()
    {
    }

    /// <summary>
    /// Called after Tab, or a dialog or popup that has opened, has given the keyboard to this visual, and not a click or the app. A field selects its text then.
    /// </summary>
    internal virtual void OnReachedByTab()
    {
    }
}
