// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The content of a <see cref="Tab"/>. It is in the tree only while the tab is open, so what is in a hidden one does not run and draws nothing.</summary>
internal sealed class TabPage : Visual
{
    private readonly Tab _tab;
    private Func<Visual>? _create;

    public TabPage(Tab tab, Func<Visual>? create)
    {
        (_tab, _create) = (tab, create);

        // Keeps the control that had the keyboard last.
        GetInput();
    }

    public Visual? Content
    {
        get => GetOnlyChild();
        set
        {
            _create = null;
            SetOnlyChild(value);
        }
    }

    /// <inheritdoc/>
    internal override Visual? WantedFocus => _tab.FocusTarget;

    /// <summary>Makes the content when it is not there.</summary>
    public void Fill()
    {
        if (_create is { } create && GetOnlyChild() is null)
        {
            SetOnlyChild(create());
        }
    }

    /// <summary>Drops a content that can be made again.</summary>
    public void Drop()
    {
        if (_create is not null)
        {
            SetOnlyChild(null);
        }
    }

    /// <summary>Gives the keyboard to the control that had it last here, or to the one that the app has named, or to the first one. One that comes with this frame gets it then.</summary>
    /// <returns>Whether one has it now.</returns>
    public bool TakeFocus()
    {
        if (SystemWindow is not { } window)
        {
            return false;
        }

        if (!IsSelfOrAround(window.FocusedVisual) && !(Input!.LastFocused is { } last && IsSelfOrAround(last) && last.Focus()))
        {
            window.FocusIn(this);
        }

        return IsSelfOrAround(window.FocusedVisual);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.Name) = (Role.TabPanel, _tab.Text);

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context) => Content is { } content ? context.Measure(content, context.Constraints) : default;

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        if (Content is { } content)
        {
            context.Arrange(content, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }
}

/// <summary>Shows the page of the open tab of a <see cref="TabView"/>.</summary>
internal sealed class TabBody(TabView view) : Structure
{
    private Tab? _shown;

    /// <summary>Gets or sets whether the page that comes next gets the keyboard.</summary>
    private bool TakesFocus { get; set; }

    internal override void UpdateContent()
    {
        var tab = view.OpenTab;

        // What the functions of the app read belongs to the visuals, and must not make them again.
        using var untracked = Run.Untracked();
        var isWanted = TakesFocus;
        var takesFocus = isWanted || SystemWindow!.HasFocusPlaceIn(this);
        TakesFocus = false;
        if (!ReferenceEquals(tab, _shown))
        {
            var old = _shown;
            tab?.Page.Fill();
            SetContent(tab?.Page);
            _shown = tab;
            if (old is { KeepsContent: false })
            {
                old.Page.Drop();
            }
        }

        // Without a control in it, the keyboard is on the tab.
        using var handOver = isWanted ? default : SystemWindow!.HandFocusOver();
        if (takesFocus && tab is not null && !tab.Page.TakeFocus())
        {
            view.FocusTab(tab);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (view.HasContentApart)
        {
            view.OnKeyDown(ref e);
        }
    }

    /// <inheritdoc/>
    internal override void OnFocusLeft(Visual? next) => view.KeepAsLast();

    /// <summary>A tab leaves the view, and its page does so at once: the tab can go to another view.</summary>
    public void Release(Tab tab)
    {
        if (ReferenceEquals(tab, _shown))
        {
            SetContent(null);
            _shown = null;
            if (!tab.Bind.KeepsContent.Peek())
            {
                tab.Page.Drop();
            }
        }
    }

    /// <summary>Gives the keyboard to the open page, also when it is the same one as before.</summary>
    public void TakeFocus()
    {
        TakesFocus = true;
        InvalidateContent();
    }
}
