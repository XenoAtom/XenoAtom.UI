// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Shows the visual that a function returns, and calls the function again when a value changes that it has read.</summary>
/// <example>
/// <code>
/// new ComputedVisual(() => kind.Value switch
/// {
///     Kind.Text => new TextBlock(text),
///     _ => new Button("Open"),
/// });
/// </code>
/// </example>
/// <remarks>
/// Each change makes a new visual, and what the user has done in the old one is gone. So read in the function only what decides which visual it
/// is, and give the values to the visuals: <c>new TextBlock(() => name.Value)</c>. For two cases, <see cref="If"/> is simpler.
/// </remarks>
public sealed class ComputedVisual : Structure
{
    private readonly Func<Visual?> _build;

    /// <summary>Initializes a new instance of the <see cref="ComputedVisual"/> class.</summary>
    /// <param name="build">Makes the visual, or returns <see langword="null"/> for nothing. It can also return the one from the last time.</param>
    /// <exception cref="ArgumentNullException"><paramref name="build"/> is <see langword="null"/>.</exception>
    public ComputedVisual(Func<Visual?> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        _build = build;
    }

    internal override void UpdateContent()
    {
        var content = _build();
        using var untracked = Run.Untracked();
        SetContent(content);
    }
}
