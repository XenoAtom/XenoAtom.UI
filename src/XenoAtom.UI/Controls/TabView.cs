// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections;
using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Documents side by side, of which one is open. The user closes them, brings them into another order, and finds those that have no room in a menu.</summary>
/// <remarks>
/// <code>
/// var tabs = new TabView(
///     new Tab("Program.cs", () => new Editor(program)) { Icon = Icons.Code },
///     new Tab("Theme.cs", () => new Editor(theme)) { Icon = Icons.Code });
/// </code>
/// <para>
/// Only the content of the open tab is in the tree. That of a hidden one stays in memory, and nothing in it runs. When a tab opens, the keyboard goes to the control in it that
/// had it last.
/// </para>
/// <para>
/// Ctrl+Tab and Ctrl+PageDown go to the next tab from everywhere in the view, and Ctrl+W closes the open one. On the tabs the arrows go from one to the next, and Delete closes one.
/// </para>
/// <para>
/// With <see cref="HasContentApart"/> the tabs can be in the title bar, and <see cref="ContentPart"/> in the window:
/// </para>
/// <code>
/// var tabs = new TabView { HasContentApart = true, NewTabCommand = open };
/// window.TitleBar = new TitleBar { Content = tabs };
/// window.Content = tabs.ContentPart;
/// </code>
/// </remarks>
public sealed partial class TabView : Control
{
    private readonly OverflowRow _row;
    private readonly TabBody _body;
    private readonly Button _more;
    private readonly Menu _menu = new();
    private readonly TabList _tabs;

    // The tabs in the menu with all of them, as it was opened last.
    private readonly List<(Tab Tab, MenuItem Item)> _listed = [];

    // Whether somebody has opened a tab. Only then it outlives a hot reload: else it is the one of the new code.
    private bool _isUsed;

    // The tab that the pointer holds, where it was taken, and its place before.
    private Tab? _held;
    private PointF64 _grip;
    private int _heldFrom;

    private Visual? _newTab;

    /// <summary>Initializes a new instance of the <see cref="TabView"/> class.</summary>
    /// <param name="tabs">The tabs. The first one is open.</param>
    /// <exception cref="ArgumentNullException">One of them is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">One of them is in a visual already.</exception>
    public TabView(params ReadOnlySpan<Tab> tabs)
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        _more = new Button(new HStack(new TextBlock().Text(() => $"+{GetHiddenCount()}"), new Icon(Icons.ChevronDown)) { Spacing = 2 }) { Kind = ButtonKind.Quiet, IsTool = true }
            .Name(() => UIStrings.Of(this).AllTabs);
        _more.Clicked += (_, _) => OpenList();
        AddChild(_row = new OverflowRow(_more) { Spacing = 2, Role = Role.TabList, GetImportance = tab => ReferenceEquals(tab, SelectedTab) ? int.MaxValue : 0 });
        AddChild(_body = new TabBody(this) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch });
        _tabs = new TabList(_row);
        AddCommands();
        foreach (var tab in tabs)
        {
            Add(tab);
        }
    }

    /// <summary>Called when somebody has opened another tab, and not when the app sets <see cref="SelectedTab"/>.</summary>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? SelectionChanged;

    /// <summary>Gets the tabs in their order. A function that reads them runs again when it changes.</summary>
    public IReadOnlyList<Tab> Tabs => _tabs;

    /// <summary>Gets or sets the open tab. The first tab that is added is open, and after the open one is closed, the next one is.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial Tab? SelectedTab { get; set; }

    /// <summary>Gets or sets whether the user can close tabs. By default <see langword="true"/>. See also <see cref="Tab.CanClose"/>.</summary>
    [Bindable]
    public partial bool CanCloseTabs { get; set; } = true;

    /// <summary>Gets or sets whether the user can move tabs, with the pointer or with Alt and an arrow. By default <see langword="true"/>.</summary>
    [Bindable]
    public partial bool CanMoveTabs { get; set; } = true;

    /// <summary>Gets or sets the space between the edge of the plate and the content. By default 12.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial InsetsF64 Padding { get; set; } = new InsetsF64(12);

    /// <summary>
    /// Gets whether the view has only the tabs, and the app puts <see cref="ContentPart"/> into another visual of the same window. Then the keys of the tabs work everywhere in the window. By default
    /// <see langword="false"/>.
    /// </summary>
    public bool HasContentApart
    {
        get;
        init
        {
            if (value == field)
            {
                return;
            }

            field = value;
            if (value)
            {
                RemoveChild(_body);
            }
            else
            {
                AddChild(_body);
            }
        }
    }

    /// <summary>
    /// Gets whether Ctrl+Tab, Ctrl+PageDown and Ctrl+W work everywhere in the view. By default <see langword="true"/>. Turn it off for tabs inside a tab of another view, so
    /// that these keys are for the outer one. The keys on the tabs themselves always work.
    /// </summary>
    public bool HasKeys
    {
        get;
        init
        {
            if (value == field)
            {
                return;
            }

            field = value;
            if (value)
            {
                AddCommands();
            }
            else
            {
                foreach (var command in Commands.Where(static command => command.IsDefault).ToArray())
                {
                    Commands.Remove(command);
                }
            }
        }
    } = true;

    /// <summary>
    /// Gets or sets what the button behind the last tab does, such as to open one more, or <see langword="null"/> for no button. The keys of the command work only when it is also in the
    /// <see cref="Visual.Commands"/> of a visual, such as the window.
    /// </summary>
    /// <exception cref="ArgumentException">The command has no icon.</exception>
    public Command? NewTabCommand
    {
        get
        {
            _ = Children;
            return field;
        }
        set
        {
            VerifyAccess();
            if (ReferenceEquals(field, value))
            {
                return;
            }

            Button? button = null;
            if (value is not null)
            {
                button = Button.IconOnly(value);
                (button.Kind, button.IsTool) = (ButtonKind.Quiet, true);
            }

            if (_newTab is { } old)
            {
                RemoveChild(old);
            }

            (field, _newTab) = (value, button);
            if (button is not null)
            {
                AddChild(button);
            }
        }
    }

    /// <summary>Gets the button of <see cref="NewTabCommand"/>, or <see langword="null"/>. A renderer gives it its place and draws it.</summary>
    public Visual? NewTabPart
    {
        get
        {
            _ = Children;
            return _newTab;
        }
    }

    /// <summary>Gets the docking area whose tabs these are, or <see langword="null"/>. It decides what is open and in which order, and draws the plate as a frame.</summary>
    internal Docking.DockView? Dock { get; init; }

    /// <summary>Gets or sets whether the row is in the title of a window. Then its free part moves the window.</summary>
    [Bindable]
    internal partial bool IsInTitle { get; set; }

    /// <summary>Gets or sets how much of the row at its start and at its end is for the buttons of the window.</summary>
    [Bindable(Kind = PropertyKind.Place)]
    internal partial InsetsF64 RowInsets { get; set; }

    /// <summary>Gets what a docking area shows at the end of the row, or <see langword="null"/>.</summary>
    internal Visual? EndPart
    {
        get;
        init
        {
            field = value;
            if (value is not null)
            {
                AddChild(value);
            }
        }
    }

    /// <summary>Gets or sets whether a docking area shows it above the others, while its tools are folded. Then it has a ground of its own.</summary>
    [Bindable]
    internal partial bool IsAbove { get; set; }

    /// <summary>Gets or sets whether it is in a window that floats above other panes. Then it has the ground of what floats, so that a text above another one is not read as a part of it.</summary>
    [Bindable]
    internal partial bool IsFloating { get; set; }

    /// <summary>Gets the ground of the plate and of the open tab.</summary>
    internal ThemeColor PlateColor => IsFloating ? ThemeColor.Float : ThemeColor.Plate;

    /// <summary>Gets where the pointer has taken the tab that it holds.</summary>
    internal PointF64 Grip => _grip;

    /// <summary>Gets the row of the tabs.</summary>
    internal OverflowRow Row => _row;

    /// <summary>Gets the visual with the tabs. A renderer gives it its place and draws it.</summary>
    public Visual TabsPart => _row;

    /// <summary>Gets the visual with the content of the open tab. A renderer gives it its place and draws it, unless <see cref="HasContentApart"/> is set: then the app puts it somewhere, and it fills the room that it gets.</summary>
    public Visual ContentPart => _body;

    /// <summary>Gets <see cref="SelectedTab"/> when it is in this view, or <see langword="null"/>.</summary>
    internal Tab? OpenTab => SelectedTab is { } tab && ReferenceEquals(tab.View, this) ? tab : null;

    /// <summary>Adds a tab at the end. The first one is open.</summary>
    /// <param name="tab">The tab.</param>
    /// <exception cref="ArgumentNullException"><paramref name="tab"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="tab"/> is in a visual already.</exception>
    public void Add(Tab tab) => Insert(_tabs.UntrackedCount, tab);

    /// <summary>Adds a tab at a place among the others.</summary>
    /// <param name="index">The place.</param>
    /// <param name="tab">The tab.</param>
    /// <exception cref="ArgumentNullException"><paramref name="tab"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative or greater than the number of tabs.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="tab"/> is in a visual already.</exception>
    public void Insert(int index, Tab tab)
    {
        ArgumentNullException.ThrowIfNull(tab);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)index, (uint)_tabs.UntrackedCount, nameof(index));
        _row.Insert(index, tab);
        tab.View = this;
        if (Bind.SelectedTab.Peek() is null)
        {
            Choose(tab);
        }
    }

    /// <summary>Takes a tab away without a question. When it was the open one, the next one is.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>Whether it was in this view.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tab"/> is <see langword="null"/>.</exception>
    public bool Remove(Tab tab)
    {
        ArgumentNullException.ThrowIfNull(tab);
        if (!ReferenceEquals(tab.Bind.View.Peek(), this))
        {
            return false;
        }

        if (ReferenceEquals(_held, tab))
        {
            // It goes, so its place in the row is no news any more.
            Release();
        }

        var hadKeyboard = tab.Bind.IsFocused.Peek();
        if (ReferenceEquals(Bind.SelectedTab.Peek(), tab))
        {
            var index = _row.UntrackedItems.IndexOf(tab);
            Choose(FindUsable(index + 1, 1, wraps: false) ?? FindUsable(index - 1, -1, wraps: false));
        }

        if (_listed.FindIndex(listed => ReferenceEquals(listed.Tab, tab)) is >= 0 and var place)
        {
            _menu.Remove(_listed[place].Item);
            _listed.RemoveAt(place);
        }

        _body.Release(tab);
        tab.Leave();
        _row.Remove(tab);
        if (hadKeyboard && Dock is null && Bind.SelectedTab.Peek() is { } next)
        {
            FocusTab(next);
        }

        return true;
    }

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        base.OnAttached();
        if (HasContentApart && HasKeys)
        {
            // The keyboard is in the content, and that is not in this view.
            (SystemWindow!.TabsApart ??= []).Insert(0, this);
            AddKeysToWindow();
        }
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        if (HasContentApart && HasKeys)
        {
            foreach (var command in Commands)
            {
                SystemWindow!.Commands.Remove(command);
            }

            SystemWindow!.TabsApart!.Remove(this);
            if (SystemWindow.TabsApart is [var other, ..])
            {
                other.AddKeysToWindow();
            }
        }

        base.OnDetached();
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetTabView(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Group;

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (e is { Key: Key.PageDown or Key.PageUp, Modifiers: KeyModifiers.Control } && HasKeys && HasSeveral())
        {
            e.IsHandled = true;
            OpenNext(e.Key == Key.PageDown ? 1 : -1);
        }
    }

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => Dock is not null && !Bind.IsInTitle.Peek();

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button == PointerButton.Left && Dock is { } dock && e.Kind != PointerKind.Touch && IsOverRow(e))
        {
            e.IsHandled = true;
            if (OpenTab is { } tab)
            {
                Open(tab, takesFocus: true);
                if (e.ClickCount == 2)
                {
                    dock.MaximizeGroup(tab);
                }
            }
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (e.IsDragging && Dock?.TryLiftGroup(this) == true)
        {
            e.IsHandled = true;
        }
    }

    private bool IsOverRow(in PointerEvent e) => new RectF64(default, TabsPart.Bind.Size.Peek()).Contains(e.GetPosition(TabsPart)) || e.GetPosition(this).Y < TabsPart.Bind.Size.Peek().Height;

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        if (old is TabView { _isUsed: true } view && view.IndexOf(view.SelectedTab) is >= 0 and var index && index < _tabs.UntrackedCount && _tabs.Get(index) is var tab && tab.Text == view.SelectedTab!.Text)
        {
            _isUsed = true;
            Choose(tab);
        }
    }

    /// <summary>Gets the place of a tab among the others, or -1.</summary>
    internal int IndexOf(Tab? tab) => tab is null ? -1 : _row.Items.IndexOf(tab);

    /// <summary>Opens a tab as the user does.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="takesFocus">Whether the keyboard goes into its content.</param>
    internal void Open(Tab tab, bool takesFocus)
    {
        if (!ReferenceEquals(tab.Bind.View.Peek(), this) || !tab.IsVisible || !tab.IsEffectivelyEnabled)
        {
            return;
        }

        var isOther = !ReferenceEquals(tab, Bind.SelectedTab.Peek());
        if (isOther)
        {
            _isUsed = true;
            Choose(tab);

            // A tab of a function stays, and then nothing has changed.
            isOther = ReferenceEquals(tab, Bind.SelectedTab.Peek());
        }

        if (takesFocus && ReferenceEquals(tab, Bind.SelectedTab.Peek()))
        {
            _body.TakeFocus();
        }

        if (isOther)
        {
            Raise(SelectionChangedEvent);
        }
    }

    /// <summary>Gives the keyboard to a tab, or to the button with the list when no tab has room.</summary>
    internal void FocusTab(Tab tab)
    {
        if (!tab.Focus())
        {
            _more.Focus();
        }
    }

    /// <summary>A key comes to a tab.</summary>
    internal void OnTabKey(Tab tab, ref KeyEvent e)
    {
        if (e is { Modifiers: KeyModifiers.Alt, Key: Key.Left or Key.Right } && _held is null && Bind.CanMoveTabs.Peek() && Dock?.CanLift(tab) != false)
        {
            e.IsHandled = true;
            MoveTab(tab, (e.Key == Key.Right) == IsRightToLeft ? -1 : 1);
            return;
        }

        if (e.Modifiers != KeyModifiers.None)
        {
            return;
        }

        if (_held is not null)
        {
            // The hand has the tab. Only Escape means it.
            if (e.Key == Key.Escape)
            {
                e.IsHandled = true;
                CancelDrag();
            }

            return;
        }

        var (forth, back) = IsRightToLeft ? (Key.Left, Key.Right) : (Key.Right, Key.Left);
        var index = _row.UntrackedItems.IndexOf(tab);
        var next = e.Key == forth ? FindUsable(index + 1, 1, wraps: true)
            : e.Key == back ? FindUsable(index - 1, -1, wraps: true)
            : e.Key == Key.Home ? FindUsable(0, 1, wraps: false)
            : e.Key == Key.End ? FindUsable(_tabs.UntrackedCount - 1, -1, wraps: false)
            : null;
        if (next is not null)
        {
            e.IsHandled = true;
            Open(next, takesFocus: false);
            if (ReferenceEquals(next, Bind.SelectedTab.Peek()))
            {
                FocusTab(next);
            }
        }
        else if (e.Key is Key.Enter or Key.Space)
        {
            e.IsHandled = true;
            Open(tab, takesFocus: true);
        }
        else if (e.Key == Key.Delete && tab.CanBeClosed)
        {
            e.IsHandled = true;
            tab.RequestClose();
        }
    }

    /// <summary>Brings the tabs into another order.</summary>
    /// <param name="tab">A tab of this view.</param>
    /// <param name="index">Its new place.</param>
    internal void MoveTo(Tab tab, int index) => _row.Move(_row.UntrackedItems.IndexOf(tab), index);

    /// <summary>Opens a tab without a word to anybody.</summary>
    internal void ChooseFromDock(Tab? tab) => Choose(tab);

    /// <summary>Gives the keyboard to what is in the open tab, as soon as it is there.</summary>
    internal void FocusContent() => _body.TakeFocus();

    /// <summary>Gets whether the pointer holds a tab.</summary>
    internal bool IsHeld(Tab tab) => ReferenceEquals(_held, tab);

    /// <summary>The pointer has taken a tab.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="grip">Where it was taken, from its left side.</param>
    internal void BeginDrag(Tab tab, PointF64 grip) => (_held, _grip, _heldFrom) = (tab, grip, _row.UntrackedItems.IndexOf(tab));

    /// <summary>The pointer moves the tab that it holds.</summary>
    /// <param name="pointer">Where the pointer is, from the left side of the row.</param>
    internal void Drag(double pointer)
    {
        if (_held is not { } tab || !Bind.CanMoveTabs.Peek() || Dock?.CanLift(tab) == false)
        {
            return;
        }

        var width = tab.Bind.Size.Peek().Width;
        var left = pointer - _grip.X;
        tab.IsDragged = true;
        _row.MoveHeld(tab, Bind.IsRightToLeft.Peek() ? _row.Bind.Size.Peek().Width - left - width : left);
    }

    /// <summary>The pointer lets the tab go, which goes to its place.</summary>
    internal void EndDrag()
    {
        if (Release() is { } tab)
        {
            Dock?.OnTabMoved(this, tab);
        }
    }

    /// <summary>The user does not want to move the tab any more.</summary>
    internal void CancelDrag()
    {
        if (Release() is { } tab)
        {
            _row.Move(_row.UntrackedItems.IndexOf(tab), Math.Min(_heldFrom, _tabs.UntrackedCount - 1));
        }
    }

    /// <summary>Takes the tab from the pointer.</summary>
    /// <returns>The tab when the pointer has moved it.</returns>
    private Tab? Release()
    {
        if (_held is not { } tab)
        {
            return null;
        }

        var isMoved = tab.Bind.IsDragged.Peek();
        _held = null;
        tab.IsDragged = false;
        _row.Held = null;
        return isMoved ? tab : null;
    }

    private void AddCommands()
    {
        AddCommand(static words => words.NextTab, static view => view.OpenNext(1), new KeyGesture(Key.Tab, KeyModifiers.Control), static view => view.HasSeveral(), isRepeatable: true);
        AddCommand(static words => words.PreviousTab, static view => view.OpenNext(-1), new KeyGesture(Key.Tab, KeyModifiers.Control | KeyModifiers.Shift), static view => view.HasSeveral(), isRepeatable: true);
        AddCommand(static words => words.CloseTab, static view => view.OpenTab?.RequestClose(), KeyGesture.Primary(Key.W), static view => view.OpenTab is { CanBeClosed: true });
    }

    private void AddCommand(Func<UIStrings, string> getText, Action<TabView> execute, KeyGesture gesture, Func<TabView, bool> canExecute, bool isRepeatable = false)
    {
        var command = new Command(getText(UIStrings.English), () => execute(FindTarget())) { Gesture = gesture, IsRepeatable = isRepeatable, IsDefault = true, CanExecute = () => canExecute(FindTarget()) };
        command.Bind.Text.BindTo(new Computed<string>(() => getText(UIStrings.Of(this))));
        Commands.Add(command);
    }

    private void AddKeysToWindow()
    {
        foreach (var command in Commands)
        {
            // Another view can have added the same keys. They find the right one of all views.
            if (!SystemWindow!.Commands.Contains(command))
            {
                SystemWindow.Commands.Add(command);
            }
        }
    }

    /// <summary>Finds the view that the keys of the window mean: the one with the keyboard, and otherwise the one of those that can be used that had it last.</summary>
    private TabView FindTarget()
    {
        if (!HasContentApart || SystemWindow is not { TabsApart: { Count: > 1 } views } window)
        {
            return this;
        }

        var focused = window.FocusedVisual;
        foreach (var view in views)
        {
            if (Window.IsInPlace(view, focused) || Window.IsInPlace(view._body, focused))
            {
                return view;
            }
        }

        for (var i = views.Count - 1; i >= 0; i--)
        {
            // Nobody expects that a key closes a tab that is not to be seen.
            if (views[i] is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } view)
            {
                return view;
            }
        }

        return views[^1];
    }

    /// <summary>The keyboard has left the tabs or their content.</summary>
    internal void KeepAsLast()
    {
        if (HasContentApart && SystemWindow?.TabsApart is { } views && views.Remove(this))
        {
            views.Add(this);
        }
    }

    /// <inheritdoc/>
    internal override void OnFocusLeft(Visual? next) => KeepAsLast();

    private bool HasSeveral() => Tabs.Count > 1;

    /// <summary>Makes a tab the open one, unless only the app can.</summary>
    private void Choose(Tab? tab)
    {
        if (Bind.SelectedTab.CanWrite)
        {
            SelectedTab = tab;
        }
    }

    private void OpenNext(int step)
    {
        if (FindUsable(_row.UntrackedItems.IndexOf(Bind.SelectedTab.Peek()!) + step, step, wraps: true) is { } tab)
        {
            // The keyboard can go to a tab, and these keys alone do not show where it is.
            SystemWindow?.ShowFocus();
            Open(tab, takesFocus: true);
        }
    }

    /// <summary>Moves a tab behind the next one that the user sees on a way.</summary>
    private void MoveTab(Tab tab, int step)
    {
        var from = _row.UntrackedItems.IndexOf(tab);
        for (var to = from + step; to >= 0 && to < _tabs.UntrackedCount; to += step)
        {
            if (_tabs.Get(to).Bind.IsVisible.Peek())
            {
                _row.Move(from, to);
                Dock?.OnTabMoved(this, tab);
                return;
            }
        }
    }

    /// <summary>Finds the first tab on a way that can be opened, also one that has no room.</summary>
    private Tab? FindUsable(int index, int step, bool wraps)
    {
        using var untracked = Run.Untracked();
        var count = _tabs.UntrackedCount;
        for (var i = 0; i < count; i++, index += step)
        {
            if (!wraps && (index < 0 || index >= count))
            {
                return null;
            }

            index = (index + count) % count;
            if (_tabs.Get(index) is { IsVisible: true, IsEffectivelyEnabled: true } tab)
            {
                return tab;
            }
        }

        return null;
    }

    private string GetHiddenCount() => _row.LeftOutCount.ToString("N0", CultureInfo.CurrentCulture);

    private void OpenList()
    {
        _menu.Clear();
        _listed.Clear();
        foreach (var tab in Tabs)
        {
            if (tab.IsVisible)
            {
                var command = new Command(tab.Bind.Text.Peek(), () => Open(tab, takesFocus: true)) { CheckedWhen = () => tab.IsSelected, CanExecute = () => tab.IsVisible && tab.IsEffectivelyEnabled };
                command.Bind.Text.BindTo(tab.Bind.Text);
                _listed.Add((tab, new MenuItem(command)));
                _menu.Add(_listed[^1].Item);
            }
        }

        _menu.Open(_more);
    }

    private sealed class TabList(OverflowRow row) : IReadOnlyList<Tab>
    {
        public int Count => row.Items.Length;

        public int UntrackedCount => row.UntrackedItems.Length;

        public Tab this[int index] => (Tab)row.Items[index];

        public Tab Get(int index) => (Tab)row.UntrackedItems[index];

        public IEnumerator<Tab> GetEnumerator()
        {
            for (var i = 0; i < Count; i++)
            {
                yield return this[i];
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
