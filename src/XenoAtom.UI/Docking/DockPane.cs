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

    /// <summary>Gets whether it is a document. A document that is closed is gone, and a tool keeps its place in the layout. By default <see langword="false"/>.</summary>
    public bool IsDocument { get; init; }

    /// <summary>Gets the name under which a view has it, or the default value while it is in none.</summary>
    public DockKey Key { get; private set; }

    /// <summary>Gets its tab, or <see langword="null"/> while nobody has seen it.</summary>
    internal Tab? Tab { get; private set; }

    /// <summary>Says which pane of a view it is.</summary>
    /// <exception cref="InvalidOperationException">It is another one already.</exception>
    internal void Name(DockKey key) => Key = Key == default || Key == key ? key : throw new InvalidOperationException($"The pane \"{Bind.Title.Peek()}\" is {Key} already. Make another one for {key}.");

    /// <summary>Gets the tab, and makes it when nobody has seen it yet.</summary>
    internal Tab GetTab(DockView view)
    {
        if (Tab is { } made)
        {
            return made;
        }

        var tab = Tab = new Tab(Bind.Title.Peek(), _create);
        tab.Bind.Text.BindTo(Bind.Title);
        tab.Bind.Icon.BindTo(Bind.Icon);
        tab.Bind.Tint.BindTo(Bind.Tint);
        tab.Bind.IsChanged.BindTo(Bind.IsChanged);
        tab.Bind.CanClose.BindTo(Bind.CanClose);
        tab.Closing += AskAsync;
        tab.Closed += (_, _) =>
        {
            view.OnClosed(this);
            Closed?.Invoke(this, EventArgs.Empty);
        };
        return tab;
    }

    private async ValueTask AskAsync(TabClosingEvent e)
    {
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
