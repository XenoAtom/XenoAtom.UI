// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Docking;

/// <summary>What an app says of a pane of a <see cref="DockView"/>: its title, its icon, and how its content is made when somebody sees it for the first time.</summary>
/// <remarks>
/// <code>
/// new DockPane("Files", () => new FileTree(folder)) { Icon = Icons.Folder }
/// </code>
/// It is no visual. The view shows its tab and its content, and takes both with all that the user has done in them to another place.
/// </remarks>
public sealed partial class DockPane
{
    private readonly Func<Visual> _create;

    /// <summary>Initializes a new instance of the <see cref="DockPane"/> class.</summary>
    /// <param name="title">What a user reads on its tab.</param>
    /// <param name="create">Makes the content when it is shown for the first time.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public DockPane(string title, Func<Visual> create)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(create);
        (Title, _create) = (title, create);
    }

    /// <summary>Called when the user wants to close the pane, but not when the app takes it away. It can say no, also after an <c>await</c>.</summary>
    public event Func<TabClosingEvent, ValueTask>? Closing;

    /// <summary>Called when the user has closed the pane.</summary>
    public event EventHandler? Closed;

    /// <summary>Gets or sets what a user reads on its tab.</summary>
    [Bindable]
    public partial string Title { get; set; }

    /// <summary>Gets or sets the icon in front of the title, or <see langword="null"/>.</summary>
    [Bindable]
    public partial IconData? Icon { get; set; }

    /// <summary>Gets or sets the color of the pane, which its open tab shows, or <see langword="null"/>. See <see cref="Tab.Tint"/>.</summary>
    [Bindable]
    public partial ThemeColor? Tint { get; set; }

    /// <summary>Gets or sets whether something in it is not saved.</summary>
    [Bindable]
    public partial bool IsChanged { get; set; }

    /// <summary>Gets or sets whether the user can close it. By default <see langword="true"/>.</summary>
    [Bindable]
    public partial bool CanClose { get; set; } = true;

    /// <summary>Gets or sets whether the user can take it to another place. By default <see langword="true"/>. See also <see cref="DockView.Accepts"/>.</summary>
    [Bindable]
    public partial bool CanMove { get; set; } = true;

    /// <summary>Gets or sets whether something goes on in it. Then a spinner is in the place of its icon.</summary>
    [Bindable]
    public partial bool IsBusy { get; set; }

    /// <summary>Gets or sets a short text at its icon while it is folded, such as the number of problems, or <see langword="null"/>.</summary>
    [Bindable]
    public partial string? Badge { get; set; }

    /// <summary>Gets or sets how much of its work is done, from 0 to 1, or <see langword="null"/>. A folded tool shows it at its icon.</summary>
    [Bindable]
    public partial double? Progress { get; set; }

    /// <summary>Gets or sets whether the user should look at it. It has a mark until it is the active pane: then the view sets this to <see langword="false"/>.</summary>
    [Bindable]
    public partial bool WantsAttention { get; set; }

    /// <summary>Gets or sets the smallest width of its group. By default 0: the view has a smallest width of its own.</summary>
    [Bindable]
    public partial double MinWidth { get; set; }

    /// <summary>Gets or sets the smallest height of its group, with the tabs. By default 0: the view has a smallest height of its own.</summary>
    [Bindable]
    public partial double MinHeight { get; set; }

    /// <summary>
    /// Gets or sets what stands at the end of the row of tabs while the pane is open, such as a <see cref="ToolBar"/> or a <see cref="SearchBox"/>, or <see langword="null"/>. It gets narrower
    /// before a tab does.
    /// </summary>
    [Bindable]
    public partial Visual? Tools { get; set; }

    /// <summary>
    /// Gets or sets the visual in the content that gets the keyboard when the user has not worked there yet, such as a text below a row of buttons. By default <see langword="null"/>: it is the
    /// first control. Set it while the content is made.
    /// </summary>
    public Visual? FocusTarget
    {
        get;
        set
        {
            field = value;
            Tab?.FocusTarget = value;
        }
    }

    /// <summary>
    /// Gets a function that makes the first items of the menu of the pane, or <see langword="null"/>. What the view can do with the pane stands below them. It is called each time the menu opens.
    /// </summary>
    public Func<IEnumerable<Visual>>? CreateMenuItems { get; init; }

    /// <summary>Gets whether the user can open the document twice, side by side. Then the view asks for a pane with the same name and another <see cref="DockKey.View"/>. By default <see langword="false"/>.</summary>
    public bool HasSeveralViews { get; init; }

    /// <summary>Gets whether it is a document. A document that is closed is gone, and a tool keeps its place in the layout. By default <see langword="false"/>.</summary>
    public bool IsDocument { get; init; }

    /// <summary>Gets the name under which a view has it, or the default value while it is in none.</summary>
    public DockKey Key { get; private set; }

    // The view that shows it now. It can go from one to another one.
    private DockView? _view;

    /// <summary>Gets its tab, or <see langword="null"/> while nobody has seen it.</summary>
    internal Tab? Tab { get; private set; }

    /// <summary>Says which pane of a view it is.</summary>
    /// <exception cref="InvalidOperationException">It is another one already.</exception>
    internal void Name(DockKey key) => Key = Key == default || Key == key ? key : throw new InvalidOperationException($"The pane \"{Bind.Title.Peek()}\" is {Key} already. Make another one for {key}.");

    /// <summary>Gets the tab, and makes it when nobody has seen it yet.</summary>
    internal Tab GetTab(DockView view)
    {
        _view = view;
        if (Tab is { } made)
        {
            return made;
        }

        var tab = Tab = new Tab(Bind.Title.Peek(), _create) { FocusTarget = FocusTarget };
        tab.Bind.Text.BindTo(Bind.Title);
        tab.Bind.Icon.BindTo(Bind.Icon);
        tab.Bind.Tint.BindTo(Bind.Tint);
        tab.Bind.IsChanged.BindTo(Bind.IsChanged);
        tab.Bind.CanClose.BindTo(Bind.CanClose);
        tab.Bind.WantsAttention.BindTo(Bind.WantsAttention);
        tab.Watch(() => IsBusy, isBusy => tab.Mark = isBusy ? new Spinner() : null);
        tab.Watch(() => IsChanged, isChanged =>
        {
            // The next file does not replace one in which somebody has written.
            if (isChanged)
            {
                _view.Keep(tab);
            }
        });
        tab.Watch(() => Tools, tools => _view.OnToolsChanged(tab, tools));
        tab.ContextMenu(() => _view.CreateMenu(this));
        tab.Closing += e => _view.AskAsync([this], e);
        tab.Closed += (_, _) => _view.OnClosed(this);
        return tab;
    }

    /// <summary>Tells the app that the user has closed it.</summary>
    internal void TellClosed() => Closed?.Invoke(this, EventArgs.Empty);

    /// <summary>Asks the app whether it can be closed.</summary>
    internal async ValueTask AskAsync(TabClosingEvent e)
    {
        if (Closing is null)
        {
            return;
        }

        foreach (var handler in Delegate.EnumerateInvocationList(Closing))
        {
            await handler(e).ConfigureAwait(true);
            if (e.IsCanceled)
            {
                return;
            }
        }
    }
}
