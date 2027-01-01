// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Gives the items of a <see cref="TreeView{T, TKey}"/> check boxes. The app keeps what is checked, and says what a check of an item means for what is in it.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <param name="isChecked">Gets whether an item is checked, or <see langword="null"/> when only a part of what is in it is. It is called again when a value that it has read changes.</param>
/// <param name="setChecked">Checks an item, or takes its check away. A press on a box that is checked in part checks all of it.</param>
/// <remarks>
/// <code>
/// sealed partial class Feature
/// {
///     public BindableList&lt;Feature&gt; Parts { get; } = [];
///
///     [Bindable]
///     public partial bool IsOn { get; set; }
///
///     public bool? IsChosen =&gt; Parts.Count == 0 ? IsOn
///         : Parts.All(p =&gt; p.IsChosen == true) ? true
///         : Parts.All(p =&gt; p.IsChosen == false) ? false : null;
///
///     public void Choose(bool isOn)
///     {
///         IsOn = isOn;
///         foreach (var part in Parts)
///         {
///             part.Choose(isOn);
///         }
///     }
/// }
/// </code>
/// </remarks>
public sealed class TreeChecks<T>(Func<T, bool?> isChecked, Action<T, bool> setChecked)
{
    /// <summary>Gets what says whether an item is checked.</summary>
    public Func<T, bool?> IsChecked { get; } = isChecked ?? throw new ArgumentNullException(nameof(isChecked));

    /// <summary>Gets what checks an item, or takes its check away.</summary>
    public Action<T, bool> SetChecked { get; } = setChecked ?? throw new ArgumentNullException(nameof(setChecked));

    /// <summary>Gets what says which items have a box, or <see langword="null"/> when all have one.</summary>
    public Func<T, bool>? ShownWhen { get; init; }

    /// <summary>Gets what creates the box of a row. Only an app that makes a <see cref="TreeChecks{T}"/> needs boxes, so NativeAOT leaves them out of the others.</summary>
    internal Func<CheckBox> CreateBox { get; } = static () => new CheckBox { IsInRow = true };
}
