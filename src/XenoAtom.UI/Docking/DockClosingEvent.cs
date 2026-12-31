// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Docking;

/// <summary>Somebody wants to close panes of a <see cref="DockView"/>.</summary>
/// <param name="panes">The panes.</param>
public sealed class DockClosingEvent(IReadOnlyList<DockPane> panes)
{
    /// <summary>Gets the panes. One question is enough for all of them, such as whether to save those with <see cref="DockPane.IsChanged"/>.</summary>
    public IReadOnlyList<DockPane> Panes => panes;

    /// <summary>Gets or sets whether all of them stay open.</summary>
    public bool IsCanceled { get; set; }
}
