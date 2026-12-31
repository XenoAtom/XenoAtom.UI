// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A window system tells that a key goes up although nobody has released it.</summary>
[TestClass]
public sealed class KeyCanceledTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AKeyThatNobodyReleased_ClicksNothing(bool isKeyCanceled)
    {
        var clicks = 0;
        var button = new Button("Go").Click(() => clicks++);
        using var app = TestApplication.Show(button);
        app.Activate();
        button.Focus();
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Space });
        Assert.IsTrue(app.Find(Role.Button).States.HasFlag(SemanticStates.Pressed));

        if (isKeyCanceled)
        {
            app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Space, IsCanceled = true });
        }
        else
        {
            app.ChangeState(WindowState.None);
            app.ChangeState(WindowState.Active);
        }

        Assert.IsFalse(app.Find(Role.Button).States.HasFlag(SemanticStates.Pressed));
        Assert.AreEqual(0, clicks);
        app.PressKey(Key.Space);
        Assert.AreEqual(1, clicks);
    }
}
