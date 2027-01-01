// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>
/// Something that a user can do with one item of a list: a button at the end of its row, see <see cref="ItemsView{T, TKey}.ItemActions"/>, and an entry at the top of the menu of the row.
/// </summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <remarks>
/// <code>
/// tasks.ItemActions =
/// [
///     new("Star", Icons.Star, static t =&gt; t.IsStarred ^= true) { CheckedWhen = static t =&gt; t.IsStarred },
///     new("Send", Icons.Play, SendAsync) { ShownWhen = static t =&gt; t.IsReady },
/// ];
/// </code>
/// The functions run again after a change of a bindable value that they have read, and when the item is written again into its list.
/// </remarks>
public sealed class ItemAction<T>
{
    private readonly Action<T>? _execute;
    private readonly Func<T, Task>? _executeAsync;

    /// <summary>Initializes a new instance of the <see cref="ItemAction{T}"/> class.</summary>
    /// <param name="text">What a user reads in the menu and in the tooltip of the button.</param>
    /// <param name="icon">What is on the button.</param>
    /// <param name="execute">What it does with the item.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    [OverloadResolutionPriority(-1)]
    public ItemAction(string text, IconData icon, Action<T> execute) : this(text, icon)
    {
        ArgumentNullException.ThrowIfNull(execute);
        _execute = execute;
    }

    /// <summary>Initializes a new instance of the <see cref="ItemAction{T}"/> class for something that takes a while. The button is off until it has ended.</summary>
    /// <param name="text">What a user reads in the menu and in the tooltip of the button.</param>
    /// <param name="icon">What is on the button.</param>
    /// <param name="execute">What it does with the item.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public ItemAction(string text, IconData icon, Func<T, Task> execute) : this(text, icon)
    {
        ArgumentNullException.ThrowIfNull(execute);
        _executeAsync = execute;
    }

    private ItemAction(string text, IconData icon)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(icon);
        (Text, Icon) = (text, icon);

        // Only an app that makes an action needs the buttons and the menu. So NativeAOT leaves them out of the others.
        CreatePart = static (list, items) => new RowActionsPart<T>(list, items);
    }

    /// <summary>Gets what a user reads.</summary>
    public string Text { get; }

    /// <summary>Gets what is on the button.</summary>
    public IconData Icon { get; }

    /// <summary>Gets what says whether the action can be used now, or <see langword="null"/> when it always can. Otherwise the button is there and is off.</summary>
    public Func<T, bool>? CanExecute { get; init; }

    /// <summary>Gets what says whether that what the action turns on and off is on, or <see langword="null"/> when it turns nothing on.</summary>
    public Func<T, bool>? CheckedWhen { get; init; }

    /// <summary>Gets what says for which items the action is there, or <see langword="null"/> for all of them.</summary>
    public Func<T, bool>? ShownWhen { get; init; }

    internal Func<ItemsView, IRowItems<T>, RowActions<T>> CreatePart { get; }

    /// <summary>Makes the command for the item of a row. The row can get another item later, so nothing here keeps one.</summary>
    /// <param name="item">The item.</param>
    internal Command CreateCommand(State<T> item)
    {
        var (canExecute, checkedWhen) = (CanExecute, CheckedWhen);
        Func<bool>? canRun = canExecute is null ? null : () => canExecute(item.Value);
        Func<bool>? isChecked = checkedWhen is null ? null : () => checkedWhen(item.Value);
        return _executeAsync is { } executeAsync
            ? new Command(Text, () => executeAsync(item.Value)) { Icon = Icon, CanExecute = canRun, CheckedWhen = isChecked }
            : new Command(Text, () => _execute!(item.Value)) { Icon = Icon, CanExecute = canRun, CheckedWhen = isChecked };
    }
}
