// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.ExceptionServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>One document of a <see cref="TabView"/>: its name, and the visual that is shown while it is open.</summary>
/// <remarks>
/// <code>
/// var tab = new Tab("Program.cs", () => new Editor(file)) { Icon = Icons.Code }.IsChanged(() => file.IsChanged);
/// tab.Closing += async e => e.IsCanceled = file.IsChanged &amp;&amp; !await AskToSaveAsync(file);
/// </code>
/// </remarks>
public sealed partial class Tab : Control
{
    private readonly HStack _label;

    // How often it has left a view, and for which of these times a question is open. An answer is only for the tab as it was when somebody asked.
    private int _stay;
    private int _askedStay = -1;

    /// <summary>Initializes a new instance of the <see cref="Tab"/> class.</summary>
    /// <param name="text">What a user reads.</param>
    /// <param name="content">What is shown while the tab is open. It stays in memory while it is hidden.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="content"/> is in a visual already.</exception>
    public Tab(string text, Visual content) : this(create: null, text)
    {
        ArgumentNullException.ThrowIfNull(content);
        Page.Content = content;
    }

    /// <summary>Initializes a new instance of the <see cref="Tab"/> class whose content is made when the tab is opened for the first time.</summary>
    /// <param name="text">What a user reads.</param>
    /// <param name="create">Makes the content. See <see cref="KeepsContent"/>.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public Tab(string text, Func<Visual> create) : this(create ?? throw new ArgumentNullException(nameof(create)), text)
    {
    }

    private Tab(Func<Visual>? create, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
        Page = new TabPage(this, create);
        AddChild(_label = new HStack(new Icon().Data(() => Icon).IsVisible(() => Icon is not null && Mark is null), new TextBlock { MaxLines = 1 }.Text(() => Text)) { Spacing = 7 });
        AddChild(ClosePart = new TabCloseButton(this));
    }

    /// <summary>Called when the user wants to close the tab, but not when the app removes it. It can say no, also after an <c>await</c>.</summary>
    /// <remarks>While an answer is open, another request to close does nothing.</remarks>
    public event Func<TabClosingEvent, ValueTask>? Closing;

    /// <summary>Called when the user has closed the tab. It is in no <see cref="TabView"/> any more.</summary>
    public event EventHandler? Closed;

    /// <summary>Gets or sets what a user reads.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string Text { get; set; }

    /// <summary>Gets or sets the icon in front of the text, or <see langword="null"/>.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial IconData? Icon { get; set; }

    /// <summary>Gets or sets a visual in front of the text, in the place of the <see cref="Icon"/>, such as a picture in colors of its own. By default <see langword="null"/>.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Mark
    {
        get
        {
            _ = _label.Children;
            return field;
        }
        set
        {
            if (ReferenceEquals(field, value))
            {
                return;
            }

            if (value is not null)
            {
                _label.Insert(0, value);
            }

            if (field is not null)
            {
                _label.Remove(field);
            }

            field = value;
        }
    }

    /// <summary>
    /// Gets or sets the color of what the tab shows, such as one that the user has given a folder. The open tab has <see cref="Theme.GetTint"/> of it as its ground, and a line in it. By default
    /// <see langword="null"/>: it has the ground of the plate.
    /// </summary>
    [Bindable]
    public partial ThemeColor? Tint { get; set; }

    /// <summary>Gets or sets whether something in it is not saved. Then a dot is in the place of the cross.</summary>
    [Bindable]
    public partial bool IsChanged { get; set; }

    /// <summary>Gets or sets whether the user can close it. By default <see langword="true"/>. See also <see cref="TabView.CanCloseTabs"/>.</summary>
    [Bindable]
    public partial bool CanClose { get; set; } = true;

    /// <summary>
    /// Gets or sets whether a content that a function makes stays in memory while the tab is hidden, with all that the user has done in it. By default <see langword="true"/>.
    /// With <see langword="false"/> it is made again each time. In both cases nothing in a hidden tab runs or draws.
    /// </summary>
    [Bindable]
    public partial bool KeepsContent { get; set; } = true;

    /// <summary>Gets or sets what is shown while the tab is open. It is <see langword="null"/> while a function has not made it.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Content
    {
        get => Page.Content;
        set => Page.Content = value;
    }

    /// <summary>
    /// Gets or sets the visual in the content that gets the keyboard when the user has not worked there yet, such as a text below a row of buttons. By default <see langword="null"/>: it is the
    /// first control. Afterwards it is always the one that had it last.
    /// </summary>
    public Visual? FocusTarget { get; set; }

    /// <summary>Gets whether it is the open one.</summary>
    public bool IsSelected => IsLifted || (View is { } view && ReferenceEquals(view.SelectedTab, this));

    /// <summary>Gets whether the user moves it with the pointer now.</summary>
    [Bindable]
    public partial bool IsDragged { get; internal set; }

    /// <summary>Gets the visual with the icon and the <see cref="Text"/>. A renderer gives it its place and draws it.</summary>
    public Visual LabelPart => _label;

    /// <summary>Gets the visual that closes the tab when somebody presses it. A renderer gives it its place, draws a cross or a dot there, and draws the visual itself, so that the pointer finds it. It is not visible for a tab that cannot be closed.</summary>
    public Visual ClosePart { get; }

    /// <summary>Gets or sets whether a docking area has it at the pointer, outside of a view. Then it looks like the open one.</summary>
    [Bindable]
    internal partial bool IsLifted { get; set; }

    /// <summary>Gets or sets whether a docking area keeps it before the others. Its close part lets it go.</summary>
    [Bindable]
    internal partial bool IsPinned { get; set; }

    /// <summary>Gets or sets whether the next document takes its place in a docking area.</summary>
    [Bindable]
    internal partial bool IsPreview { get; set; }

    /// <summary>Gets or sets whether the user should look at it in a docking area.</summary>
    [Bindable]
    internal partial bool WantsAttention { get; set; }

    internal TabPage Page { get; }

    /// <summary>Gets the view in which it is, or <see langword="null"/>.</summary>
    [Bindable]
    internal partial TabView? View { get; set; }

    /// <summary>Gets whether the user can close it now.</summary>
    internal bool CanBeClosed => CanClose && (IsLifted || View is { CanCloseTabs: true });

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => true;

    /// <inheritdoc/>
    /// <remarks>The arrows go from the open one to the others.</remarks>
    internal override bool IsFocusStop => IsSelected;

    /// <inheritdoc/>
    /// <remarks>The keyboard goes into the content.</remarks>
    internal override bool IsFocusedByPress => false;

    /// <inheritdoc/>
    protected internal override DragDirections TouchDrag => View is { CanMoveTabs: true } ? DragDirections.Horizontal : DragDirections.None;

    /// <inheritdoc/>
    /// <remarks><see cref="IsSelected"/> has the bit 4. A pointer that goes along the row leaves no trail.</remarks>
    protected override int FadingStates => IsSelected ? 4 : 0;

    /// <summary>Closes the tab as the user does: <see cref="Closing"/> can say no. It does nothing when the tab is in no view, or cannot be closed.</summary>
    /// <remarks>To close it without a question, use <see cref="TabView.Remove"/>.</remarks>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void RequestClose()
    {
        VerifyAccess();
        using var untracked = Reactive.Run.Untracked();
        if (View is not { } view || !CanBeClosed || !IsEffectivelyEnabled || _askedStay == _stay)
        {
            return;
        }

        var stay = _stay;
        var canClose = AskAsync(stay);
        if (!canClose.IsCompleted)
        {
            _ = CloseAsync(view, stay, view.SystemWindow?.Application, canClose.AsTask());
        }
        else if (canClose.GetAwaiter().GetResult())
        {
            Close(view, stay);
        }
    }

    /// <summary>The user has pressed the part that closes it, which lets go of a tab that is pinned.</summary>
    internal void UseClosePart()
    {
        if (Bind.IsPinned.Peek() && View?.Dock is { } dock)
        {
            dock.Pin(this, isPinned: false);
            return;
        }

        RequestClose();
    }

    /// <summary>The tab is in no view any more.</summary>
    internal void Leave()
    {
        View = null;
        _stay++;
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetTab(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Tab;
        semantics.Name = Text;
        semantics.Actions |= SemanticActions.Select;
        if (View is { } view)
        {
            semantics.Position = new SemanticPosition(view.IndexOf(this), view.Tabs.Count);
        }

        if (IsSelected)
        {
            semantics.States |= SemanticStates.Selected;
        }

        if (IsChanged || IsPinned || IsPreview)
        {
            var strings = UIStrings.Of(this);
            semantics.Value = IsChanged ? strings.TabIsNotSaved : IsPinned ? strings.TabIsPinned : strings.TabIsPreview;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action != SemanticActions.Select)
        {
            return base.OnAction(request);
        }

        View?.Open(this, takesFocus: false);
        return true;
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        switch (e.Button)
        {
            case PointerButton.Left:
                e.IsHandled = true;

                // A finger can still begin to scroll what is around it.
                if (e.Kind != PointerKind.Touch)
                {
                    View?.Open(this, takesFocus: true);
                }

                View?.BeginDrag(this, e.GetPosition(this));
                if (e.ClickCount == 2)
                {
                    View?.Dock?.Keep(this);
                }

                break;
            case PointerButton.Middle:
                e.IsHandled = CanBeClosed;
                break;
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (e.IsDragging && View is { } view && view.IsHeld(this))
        {
            e.IsHandled = true;
            if (view.Dock?.TryLift(view, this, e) != true)
            {
                view.Drag(e.GetPosition(view.TabsPart).X);
            }
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (e.Button == PointerButton.Middle)
        {
            e.IsHandled = true;
            if (e.IsInside)
            {
                RequestClose();
            }
        }
        else if (e.Button == PointerButton.Left && View is { } view && view.IsHeld(this))
        {
            e.IsHandled = true;
            view.EndDrag();
            if (e.Kind == PointerKind.Touch && e.IsInside)
            {
                view.Open(this, takesFocus: true);
            }
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled()
    {
        if (View is { } view && view.IsHeld(this))
        {
            view.CancelDrag();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e) => View?.OnTabKey(this, ref e);

    private async ValueTask<bool> AskAsync(int stay)
    {
        if (Closing is not { } closing)
        {
            return true;
        }

        _askedStay = stay;
        try
        {
            var e = new TabClosingEvent();
            foreach (var handler in Delegate.EnumerateInvocationList(closing))
            {
                await handler(e).ConfigureAwait(true);
                if (e.IsCanceled)
                {
                    return false;
                }
            }

            return true;
        }
        finally
        {
            if (_askedStay == stay)
            {
                _askedStay = -1;
            }
        }
    }

    private async Task CloseAsync(TabView view, int stay, Application? application, Task<bool> canClose)
    {
        try
        {
            if (await canClose.ConfigureAwait(true))
            {
                Close(view, stay);
            }
        }
        catch (Exception exception) when (application is not null)
        {
            // The error goes the way of all others.
            application.Loop.Fail(ExceptionDispatchInfo.Capture(exception));
        }
    }

    private void Close(TabView view, int stay)
    {
        // While somebody thought about the answer, the app can have removed it and added it again, or made it stay.
        if (stay == _stay && CanBeClosed && view.Remove(this))
        {
            Closed?.Invoke(this, EventArgs.Empty);
        }
    }
}
