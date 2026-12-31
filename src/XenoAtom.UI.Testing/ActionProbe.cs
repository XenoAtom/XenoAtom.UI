// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Testing;

/// <summary>Hears of the action of a control that <see cref="ControlContract"/> checks, such as the click of a button.</summary>
/// <remarks><code>ControlContract.Verify(static probe => new Button("Save").OnClicked(probe.Acted));</code></remarks>
public sealed class ActionProbe
{
    /// <summary>Gets how often the control has acted.</summary>
    public int Count { get; private set; }

    /// <summary>Gets whether a program was behind the last action, or <see langword="null"/> when nobody has told.</summary>
    public bool? IsFromProgram { get; private set; }

    /// <summary>Call this when the control acts. It can be the handler of its event.</summary>
    /// <param name="e">The event.</param>
    /// <exception cref="ArgumentNullException"><paramref name="e"/> is <see langword="null"/>.</exception>
    public void Acted(RoutedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        Count++;
        IsFromProgram = e.IsFromProgram;
    }

    /// <summary>Call this when the control acts, and does not tell who was behind it.</summary>
    public void Acted()
    {
        Count++;
        IsFromProgram = null;
    }
}
