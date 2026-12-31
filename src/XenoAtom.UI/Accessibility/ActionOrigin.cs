// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Accessibility;

/// <summary>
/// Who asks for an action: a test, an agent, or a person with a screen reader. An app that asks "May this program read your files?" sees with it whether a person is known to
/// have answered.
/// </summary>
public readonly record struct ActionOrigin
{
    private readonly ulong _voucher;

    private ActionOrigin(ActionSource source, ulong voucher) => (Source, _voucher) = (source, voucher);

    /// <summary>Gets the origin of an action of a test.</summary>
    public static ActionOrigin Test => new(ActionSource.Test, 0);

    /// <summary>Gets the origin of an action of an agent.</summary>
    public static ActionOrigin Agent => new(ActionSource.Agent, 0);

    /// <summary>Gets the origin of an action of a screen reader, when nobody vouches for a person.</summary>
    public static ActionOrigin ScreenReader => new(ActionSource.ScreenReader, 0);

    /// <summary>Gets who asks.</summary>
    public ActionSource Source { get; }

    /// <summary>Gets the number with which the window system vouches that a person has just pressed a key for this action, or 0.</summary>
    public ulong Voucher => _voucher;

    /// <summary>
    /// Gets whether no person is known to be behind the action. It is so for each test and each agent. An app that asks "May this program read your
    /// files?" does not take an answer from a program.
    /// </summary>
    public bool IsFromProgram => _voucher == 0;

    /// <summary>Gets the origin of an action that a person has asked a screen reader for.</summary>
    /// <param name="voucher">The number that the window system gave for the key. The bridge to the screen reader has to have it from there.</param>
    /// <returns>The origin.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="voucher"/> is 0.</exception>
    public static ActionOrigin VouchedScreenReader(ulong voucher)
    {
        ArgumentOutOfRangeException.ThrowIfZero(voucher);
        return new ActionOrigin(ActionSource.ScreenReader, voucher);
    }
}
