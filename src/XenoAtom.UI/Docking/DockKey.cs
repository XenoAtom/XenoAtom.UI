// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Docking;

/// <summary>The name of a pane in a <see cref="DockLayout"/>. It is written into the file of the layout, so it stays the same from one version of the app to the next.</summary>
/// <remarks>
/// A document that is open twice has two panes with the same <see cref="Name"/>, such as the path of its file, and another <see cref="View"/>. A text is a key too:
/// <code>
/// DockKey files = "files";
/// var second = new DockKey("/src/Program.cs", view: 1);
/// </code>
/// </remarks>
public readonly record struct DockKey
{
    private readonly string? _name;

    /// <summary>Initializes a new instance of the <see cref="DockKey"/> struct for the first view.</summary>
    /// <param name="name">The name.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    public DockKey(string name) : this(name, view: 0)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="DockKey"/> struct.</summary>
    /// <param name="name">The name.</param>
    /// <param name="view">Which view of the same thing it is: 0 for the first one.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="view"/> is negative.</exception>
    public DockKey(string name, int view)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentOutOfRangeException.ThrowIfNegative(view);
        (_name, View) = (name, view);
    }

    /// <summary>Gets the name. It is empty only for the default value, which names nothing.</summary>
    public string Name => _name ?? "";

    /// <summary>Gets which view of the same thing it is: 0 for the first one.</summary>
    public int View { get; }

    /// <summary>Gets whether it is the default value.</summary>
    internal bool IsEmpty => _name is null;

    /// <summary>Makes the key of the first view of a name.</summary>
    /// <param name="name">The name.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    public static implicit operator DockKey(string name) => new(name);

    /// <inheritdoc/>
    public override string ToString() => View == 0 ? Name : string.Create(CultureInfo.InvariantCulture, $"{Name} ({View + 1})");
}
