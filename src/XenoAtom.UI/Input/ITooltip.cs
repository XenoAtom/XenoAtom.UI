// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>A hint of a visual.</summary>
/// <remarks>Only <see cref="Controls.Tooltip"/> is one. The window goes through this interface, so a native application without hints has none of their code.</remarks>
internal interface ITooltip
{
    /// <summary>Gets what it says now, or <see langword="null"/>.</summary>
    string? Text { get; }

    /// <summary>The pointer is over the visual.</summary>
    /// <param name="owner">The visual.</param>
    /// <param name="isAtOnce">Whether the user has just seen another one, so this one does not wait.</param>
    void Enter(Visual owner, bool isAtOnce);

    /// <summary>The pointer has gone, or the user does something else.</summary>
    /// <returns>Whether the hint was open.</returns>
    bool Leave();
}
