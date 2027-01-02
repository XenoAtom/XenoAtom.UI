// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>An app does the same while somebody listens to its changes: the log hears of a write in the middle of it, and runs no code of a control then.</summary>
[TestClass]
public sealed partial class ChangeLogWriteTests
{
    private static readonly Color s_blue = Color.FromSrgb(0x4B, 0xB6, 0xFF);
    private static readonly Color s_red = Color.FromSrgb(255, 0, 0);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ASwatch_ChangesTheColorOfAPanel(bool isBound)
    {
        var color = new State<Color>(s_blue);
        var panel = isBound ? new ColorPanel(color) : new ColorPanel { Value = s_blue };
        panel.Swatches = [s_red];
        using var app = new TestApplication(() => new Window("Test") { Content = panel, Height = 900 });
        using var listening = app.Inspector.Changes.Listen();
        app.FindAll<ColorSwatch>()[^1].Press();
        Assert.AreEqual(s_red, panel.Value);
    }

    [TestMethod]
    public void AFader_ChangesTheColorOfAPanel()
    {
        var panel = new ColorPanel { Value = s_blue };
        using var app = new TestApplication(() => new Window("Test") { Content = panel, Height = 900 });
        using var listening = app.Inspector.Changes.Listen();
        app.FindAll<Slider>()[0].Focus();
        app.PressKey(Key.End);
        Assert.AreNotEqual(s_blue, panel.Value);
    }

    [TestMethod]
    public void AControl_IsNotAskedInTheMiddleOfAWrite()
    {
        var control = new HalfWritten();
        using var app = new TestApplication(() => new Window("Test") { Content = control });
        using var listening = app.Inspector.Changes.Listen();
        app.PressKey(Key.Tab);
        app.PressKey(Key.A);
        Assert.AreEqual((1, 1, 0), (control.First, control.Second, control.AskedInAWrite));

        // The question comes later, and the entries are there.
        Assert.IsTrue(app.Inspector.Changes.GetEntries().Any(entry => entry is { Kind: ChangeKind.Write, Name: nameof(HalfWritten.First), NewValue: "1" }));
    }

    [TestMethod]
    public void AControlThatBecomesASecretWithItsValue_IsHidden()
    {
        var control = new HalfWritten { IsSecretFrom = 1 };
        using var app = new TestApplication(() => new Window("Test") { Content = control });
        using var listening = app.Inspector.Changes.Listen();
        app.PressKey(Key.Tab);
        app.PressKey(Key.A);
        var writes = app.Inspector.Changes.GetEntries().Where(entry => entry is { Kind: ChangeKind.Write, Name: nameof(HalfWritten.First) or nameof(HalfWritten.Second) }).ToArray();
        Assert.IsNotEmpty(writes);
        foreach (var write in writes)
        {
            Assert.IsTrue(write is { IsSecret: true, OldValue: null, NewValue: null }, write.ToString());
        }
    }

    /// <summary>Has two values that belong together, and writes one after the other.</summary>
    private sealed partial class HalfWritten : Visual
    {
        private bool _isWriting;

        [Bindable]
        public partial int First { get; set; }

        [Bindable]
        public partial int Second { get; set; }

        public int IsSecretFrom { get; init; } = int.MaxValue;

        public int AskedInAWrite { get; private set; }

        protected internal override bool IsFocusable => true;

        protected internal override void OnKeyDown(ref KeyEvent e)
        {
            if (e.Key == Key.A)
            {
                _isWriting = true;
                First++;
                Second++;
                _isWriting = false;
            }
        }

        protected internal override void Describe(ref Semantics semantics)
        {
            AskedInAWrite += _isWriting ? 1 : 0;
            semantics.Role = Role.Group;
            semantics.IsSecret = First >= IsSecretFrom;
        }

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(20 + First, 20 + Second));
    }
}
