// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Tests;

/// <summary>What a host hears of the keys when a window with a <see cref="CellGrid"/> is inside one of its own.</summary>
[TestClass]
public sealed class CellHostingTests
{
    [TestMethod]
    public void TheHost_GetsTheKeysThatTheGridDoesNotUse()
    {
        var platform = new ScriptedPlatform();
        using var runner = new ApplicationRunner(platform);
        var notes = new CellEditingTests.Notes(20, 6) { LockedColumn = 1 };
        var grid = new CellGrid(notes);
        runner.Application.Show(new Window("Plugin") { NativeParent = new NativeWindow(NativeWindowKind.Windows, 0x1001), Width = 600, Height = 300, Content = grid });
        Drain();
        var sink = platform.Windows[0].Sink;
        grid.Focus();
        Drain();

        // A letter opens the cell, and Escape closes it.
        Assert.IsTrue(Press(Key.A, 'a'));
        Assert.IsTrue(grid.IsEditing);
        Assert.IsTrue(Press(Key.B, 'b'));
        Assert.AreEqual("ab", ((CellTextEditor)grid.Editor!).Text);
        Assert.IsTrue(Press(Key.Escape));
        Assert.IsFalse(grid.IsEditing);
        Assert.AreEqual("", notes[0, 0]);

        // Nobody has a use for these.
        Assert.IsFalse(Press(Key.Escape));
        Assert.IsTrue(grid.IsFocused);
        Assert.IsFalse(Press(Key.F5));
        Assert.IsFalse(Press(Key.S, modifiers: KeyModifiers.Control));

        // A letter does nothing in a cell that cannot be changed.
        Assert.IsTrue(Press(Key.Right));
        Assert.AreEqual(new CellPosition(0, 1), grid.Selection.Active);
        Assert.IsFalse(Press(Key.A, 'a'));
        Assert.IsFalse(grid.IsEditing);

        bool Press(Key key, char? text = null, KeyModifiers modifiers = KeyModifiers.None)
        {
            var isUsed = sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyDown, Key = key, Modifiers = modifiers, MissedCharacter = text is { } letter ? new Rune(letter) : default });
            sink.HandleInput(new InputEvent { Kind = InputEventKind.KeyUp, Key = key, Modifiers = modifiers });
            Drain();
            return isUsed;
        }

        void Drain()
        {
            for (var i = 0; i < 16 && (runner.HasWork || platform.IsWoken); i++)
            {
                runner.Turn();
            }
        }
    }
}
