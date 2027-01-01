// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Lets the user write another name for an item of a <see cref="TreeView{T, TKey}"/> in its row.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <param name="getName">Gets the name of an item, or <see langword="null"/> for one that keeps its name.</param>
/// <param name="setName">Gets the new name. It is called only for another one that is valid.</param>
public sealed class TreeRename<T>(Func<T, string?> getName, Action<T, string> setName)
{
    /// <summary>Gets what gets the name of an item.</summary>
    public Func<T, string?> GetName { get; } = getName ?? throw new ArgumentNullException(nameof(getName));

    /// <summary>Gets what gets the new name.</summary>
    public Action<T, string> SetName { get; } = setName ?? throw new ArgumentNullException(nameof(setName));

    /// <summary>Gets what says why an item cannot have a name, or <see langword="null"/> for one that it can have.</summary>
    public Func<T, string, string?>? Validate { get; init; }

    /// <summary>
    /// Gets how many characters of the name are selected at the start, or <see langword="null"/> for all of them. For a file it is mostly the name without its ending, so that this stays when
    /// somebody writes at once.
    /// </summary>
    public Func<T, string, int>? GetSelected { get; init; }

    /// <summary>Gets what creates the field for a new name, from the name of the field and with what checks it. Only an app that makes a <see cref="TreeRename{T}"/> needs a text field, so NativeAOT leaves it out of the others.</summary>
    internal Func<string, State<string>, Func<string, string?>, TextBox> CreateField { get; } = static (name, text, validate) => new TextBox { Name = name }.Text(text).Validate(validate);
}
