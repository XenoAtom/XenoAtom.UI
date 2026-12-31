// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A name in a <see cref="MenuBar"/>, and the menu that it opens.</summary>
public sealed partial class MenuBarItem : Control
{
    private readonly TextBlock? _label;

    /// <summary>Initializes a new instance of the <see cref="MenuBarItem"/> class.</summary>
    /// <param name="text">What a user reads.</param>
    /// <param name="items">What is in the menu, see <see cref="Controls.Menu"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">One of the items is in a visual already.</exception>
    public MenuBarItem(string text, params ReadOnlySpan<Visual> items) : this(items)
    {
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
        AddChild(_label = new TextBlock { MaxLines = 1 }.Text(() => Text));
    }

    /// <summary>Initializes the item for the menus that have no room.</summary>
    internal MenuBarItem() : this([]) => IsMore = true;

    private MenuBarItem(ReadOnlySpan<Visual> items)
    {
        Menu = new Menu(items);
        Menu.Closed += (_, _) => Bar?.OnMenuClosed(this);
    }

    /// <summary>Gets or sets what a user reads.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string Text { get; set; } = "";

    /// <summary>
    /// Gets or sets the letter that opens the menu together with Alt, on Windows and Linux. It has to be in the <see cref="Text"/>. With <see langword="null"/>, the default,
    /// the <see cref="MenuBar"/> takes the first letter that no other name has.
    /// </summary>
    [Bindable]
    public partial char? Letter { get; set; }

    /// <summary>Gets the menu. While the bar is <see cref="MenuBar.IsInSystemMenu"/>, the system opens it, and the app cannot open it somewhere else.</summary>
    public Menu Menu { get; }

    /// <summary>Gets whether the menu is open.</summary>
    [Bindable]
    public partial bool IsOpen { get; internal set; }

    /// <summary>Gets whether it stands for the menus that have no room in the bar. It has an icon instead of a <see cref="Text"/>.</summary>
    public bool IsMore { get; }

    /// <summary>Gets the visual with the <see cref="Text"/>, or <see langword="null"/> when <see cref="IsMore"/>. A renderer gives it its place and draws it.</summary>
    public Visual? Label => _label;

    /// <summary>
    /// Gets the place of the letter that opens the menu, while the bar shows it, or <see langword="null"/>. The lower edge is the line on which the text stands. A renderer
    /// draws a line below it.
    /// </summary>
    public RectF64? LetterArea
    {
        get
        {
            if (Bar is not { ShowsLetters: true } bar || _label?.Shown is not { Lines: [var line, ..] } lines || bar.GetLetterIndex(this) is not (>= 0 and var index) || index >= lines.Text.Length)
            {
                return null;
            }

            Span<RectF64> areas = stackalloc RectF64[2];
            if (lines.GetAreas(new TextRange(index, index + 1), areas) != 1)
            {
                return null;
            }

            var position = _label.Position;
            return new RectF64(areas[0].Left, line.Baseline - 1, areas[0].Right, line.Baseline).Offset(new SizeF64(position.X + _label.GetLeft(lines), position.Y));
        }
    }

    /// <summary>Gets the bar in which it is, or <see langword="null"/>.</summary>
    [Bindable]
    internal partial MenuBar? Bar { get; private set; }

    /// <summary>Takes <see cref="Menu"/> into the tree, so that what makes items in it runs. This is for a menu that the system shows, which never opens here.</summary>
    internal void HoldMenu()
    {
        using var untracked = Reactive.Run.Untracked();
        if (Menu.Parent is null)
        {
            AddChild(Menu);
        }
    }

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => true;

    /// <inheritdoc/>
    /// <remarks>F10 and Alt go there, and Tab goes through the controls of the window.</remarks>
    internal override bool IsFocusStop => false;

    /// <inheritdoc/>
    /// <remarks>A command in the menu is for what has the keyboard.</remarks>
    internal override bool IsFocusedByPress => false;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetMenuBarItem(this);
    }

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        for (var visual = PlaceParent; visual is not null && Bar is null; visual = visual.PlaceParent)
        {
            Bar = visual as MenuBar;
        }

        Menu.Host = Bar;
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        (Bar, Menu.Host) = (null, null);
        if (ReferenceEquals(Menu.Parent, this))
        {
            // The next window can have no menu bar of the system, and then the menu opens there.
            RemoveChild(Menu);
        }
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.MenuItem;
        semantics.Name = IsMore ? UIStrings.Of(this).More : Text;
        semantics.States |= IsOpen ? SemanticStates.Expanded : SemanticStates.Collapsed;
        semantics.Actions |= SemanticActions.Press | (IsOpen ? SemanticActions.Collapse : SemanticActions.Expand);
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        switch (request.Action)
        {
            case SemanticActions.Press or SemanticActions.Expand:
                Bar?.Open(this, isByKey: SystemWindow!.IsFocusVisible);
                return IsOpen;
            case SemanticActions.Collapse:
                Menu.Close();
                return true;
            default:
                return base.OnAction(request);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left)
        {
            return;
        }

        e.IsHandled = true;

        // A finger can still begin to scroll what is around it, but not while a menu is open.
        if (e.Kind != PointerKind.Touch || Bar is { IsOpen: true })
        {
            Bar?.Open(this, isByKey: false);
        }
    }

    /// <inheritdoc/>
    /// <remarks>Who holds the button goes on into the menu, and lets it go at the item.</remarks>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (!e.IsDragging || e.Kind == PointerKind.Touch)
        {
            return;
        }

        e.IsHandled = true;
        if (Menu.Find(e.Source) is { } menu)
        {
            menu.OnPointerMoved(ref e);
        }
        else if (Bar is { IsOpen: true } bar)
        {
            // Otherwise Escape has ended it.
            bar.OnPointerOutside(e.PositionInWindow);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left)
        {
            return;
        }

        e.IsHandled = true;
        if (e.Kind == PointerKind.Touch)
        {
            if (e.IsInside && !IsOpen)
            {
                Bar?.Open(this, isByKey: false);
            }
        }
        else if (e.IsDragging && Menu.Find(e.Source) is { } menu)
        {
            menu.OnPointerReleased(ref e);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e) => Bar?.OnItemKey(this, ref e);

    /// <inheritdoc/>
    protected internal override TextInputRequest? GetTextInput() => new TextInputRequest { Area = new RectF64(GetPositionInWindow(), Size) };

    /// <inheritdoc/>
    protected internal override void OnTextInput(in TextInputEvent e)
    {
        if (e is { Kind: TextInputEventKind.Commit, Text: [var letter, ..] })
        {
            Bar?.OpenWith(letter);
        }
    }

    /// <inheritdoc/>
    internal override Visual? FocusHeir => Bar?.GetHeir();

    /// <inheritdoc/>
    protected internal override void OnFocusGot() => Bar?.UpdateLetters();

    /// <inheritdoc/>
    protected internal override void OnFocusLost() => Bar?.UpdateLetters();
}
