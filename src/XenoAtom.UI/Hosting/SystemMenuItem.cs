// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Hosting;

/// <summary>An item in a menu that the system draws, see <see cref="IPlatformWindow.SetMenu"/>. It does not change: another state is another item.</summary>
public sealed class SystemMenuItem
{
    /// <summary>Initializes a new instance of the <see cref="SystemMenuItem"/> class that does something.</summary>
    /// <param name="text">What a user reads.</param>
    /// <param name="chosen">Runs on the UI thread when the user has chosen the item. The platform tells it with <see cref="IWindowSink.MenuChosen"/>.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public SystemMenuItem(string text, Action chosen) : this(text)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        Chosen = chosen;
    }

    /// <summary>Initializes a new instance of the <see cref="SystemMenuItem"/> class that opens another menu.</summary>
    /// <param name="text">What a user reads.</param>
    /// <param name="items">What is in the other menu.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public SystemMenuItem(string text, ImmutableArray<SystemMenuItem> items) : this(text) => Items = items.IsDefault ? [] : items;

    private SystemMenuItem(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
    }

    /// <summary>Gets the line between two groups.</summary>
    public static SystemMenuItem Separator { get; } = new("") { IsSeparator = true };

    /// <summary>Gets what a user reads.</summary>
    public string Text { get; }

    /// <summary>Gets what is in the menu that the item opens. It is <see langword="default"/> for an item that opens none.</summary>
    public ImmutableArray<SystemMenuItem> Items { get; }

    /// <summary>Gets whether this is the line between two groups.</summary>
    public bool IsSeparator { get; private init; }

    /// <summary>Gets whether the user can choose it.</summary>
    public bool IsEnabled { get; init; } = true;

    /// <summary>Gets whether it has the mark of something that is on.</summary>
    public bool IsChecked { get; init; }

    /// <summary>
    /// Gets the shortcut to show, or the value <see langword="default"/> for none. The key goes to the window as every other one, so that a control can use it first. A
    /// platform whose system chooses the item for it does not call <see cref="IWindowSink.MenuChosen"/> then.
    /// </summary>
    public KeyGesture Gesture { get; init; }

    /// <summary>Gets what runs on the UI thread.</summary>
    internal Action? Chosen { get; }

    /// <inheritdoc/>
    public override string ToString() => IsSeparator ? "-" : Text;
}
