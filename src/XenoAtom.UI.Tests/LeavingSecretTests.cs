// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What belongs to a secret does not stay in the scene for a moment when it goes, because a picture could show it then.</summary>
[TestClass]
public sealed class LeavingSecretTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void WhatIsInASecret_StaysOnlyWhenItIsNone(bool isSecret)
    {
        var isOpen = new State<bool>(true);
        using var app = new TestApplication(() => new Window("Test")
        {
            Content = new Field(new If(isOpen, static () => new TextBlock("hunter2")).Transition(Transition.Fade, Motion.Quarter)) { IsSecret = isSecret },
        });
        app.Turn();
        isOpen.Value = false;
        app.Turn();
        Assert.AreEqual(!isSecret, app.Window.View!.IsMoving);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ALayerAtASecret_StaysOnlyWhenItIsNone(bool isSecret)
    {
        var field = new Field(new TextBlock("•••")) { IsSecret = isSecret };
        using var app = new TestApplication(() => new Window("Test") { Content = field });
        app.Turn();
        var layer = new Layer { Content = new TextBlock("hunter2"), Anchor = field };
        layer.SetTransition(Transition.Fade, Motion.Quarter, Motion.Quarter);
        layer.Open(field);
        app.Turn();
        app.Advance(TimeSpan.FromSeconds(1));
        layer.Close();
        app.Turn();
        Assert.AreEqual(!isSecret, app.Window.View!.IsMoving);
    }

    private sealed class Field : Visual
    {
        public Field(Visual content) => AddChild(content);

        public bool IsSecret { get; init; }

        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.IsSecret) = (Role.TextBox, IsSecret);
    }
}
