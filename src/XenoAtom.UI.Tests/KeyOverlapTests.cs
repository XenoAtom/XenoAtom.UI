// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Tests;

/// <summary>Which keys of two commands stand in the way of each other.</summary>
[TestClass]
public sealed class KeyOverlapTests
{
    private static readonly KeySequence s_keys = KeyGesture.Primary(Key.K).Then(new KeyGesture(Key.S, KeyModifiers.System));

    [TestMethod]
    public void Sequences_AreComparedOnOneSystemAtATime()
    {
        // On Windows it is Ctrl+K, Windows+S beside Ctrl+K, Ctrl+S. On a Mac it is Command+K, Command+S beside Control+K, Command+S.
        var other = new KeyGesture(Key.K, KeyModifiers.Control).Then(KeyGesture.Primary(Key.S));
        Assert.IsFalse(s_keys.Overlaps(other));
        Assert.IsFalse(other.Overlaps(s_keys));
    }

    [TestMethod]
    public void SameKeysOnOneSystem_Overlap()
    {
        KeySequence[] others =
        [
            KeyGesture.Primary(Key.K).Then(KeyGesture.Primary(Key.S)), // on a Mac
            new KeyGesture(Key.K, KeyModifiers.Control).Then(new KeyGesture(Key.S, KeyModifiers.System)), // on Windows
            KeyGesture.Primary(Key.K), // its beginning, on each
            new KeyGesture(Key.K, KeyModifiers.Control), // its beginning, on Windows
        ];
        foreach (var other in others)
        {
            Assert.IsTrue(s_keys.Overlaps(other), other.ToString());
            Assert.IsTrue(other.Overlaps(s_keys), other.ToString());
        }
    }
}
