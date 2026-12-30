// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>A key that does something while it is down. By default there is none.</summary>
internal readonly struct HeldKey(in KeyEvent e)
{
    private readonly Key _key = e.Key;
    private readonly PhysicalKey _physicalKey = e.PhysicalKey;

    /// <summary>Gets whether a key is down.</summary>
    public bool IsDown => _key != Key.None;

    /// <summary>Gets whether an event is from this key. Num Lock can change its meaning while it is down, but not its place.</summary>
    public bool IsOf(in KeyEvent e) => IsDown && (_physicalKey != PhysicalKey.None && e.PhysicalKey != PhysicalKey.None ? e.PhysicalKey == _physicalKey : e.Key == _key);
}
