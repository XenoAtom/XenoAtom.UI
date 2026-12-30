// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The contract finds what is wrong only in a high contrast, or with large texts.</summary>
[TestClass]
public sealed class ControlContractLooksTests
{
    public enum Fault
    {
        None,
        KeepsItsHeight,
        IsGoneInHighContrast,
        HidesFocusInHighContrast,
        HidesOffInHighContrast,
    }

    [TestMethod]
    [DataRow(Fault.KeepsItsHeight, "Looks: TextBlock")]
    [DataRow(Fault.IsGoneInHighContrast, "Looks: There is nothing to see of it in the skin of Timbre with Marcato")]
    [DataRow(Fault.HidesFocusInHighContrast, "Looks: It looks the same with the keyboard and without it in the skin of Timbre with Marcato")]
    [DataRow(Fault.HidesOffInHighContrast, "Looks: It looks the same when it is disabled in the skin of Timbre with Marcato")]
    public void AFaultInOneLook_IsFound(Fault fault, string message)
    {
        var failure = Assert.ThrowsExactly<TestFailedException>(() => Verify(fault));
        Assert.Contains($"\n- {message}", failure.Message);

        // Every other check is content, so nobody would know without this one.
        Assert.AreEqual(1, failure.Message.Split("\n- ").Length - 1, failure.Message);
    }

    [TestMethod]
    public void AControlThatIsRight_Passes() => Verify(Fault.None);

    private static void Verify(Fault fault)
        => ControlContract.Verify(() => new Button("Save").Use(new Face(fault)), new ContractOptions { Application = new TestOptions { RecordFolder = null } });

    /// <summary>Draws a button as Timbre does, but for one fault.</summary>
    private sealed class Face(Fault fault) : TimbreButton
    {
        public override SizeHints Measure(Button control, MeasureContext context)
        {
            var hints = base.Measure(control, context);
            return fault == Fault.KeepsItsHeight ? new SizeHints(new SizeF64(60, 28)) : hints;
        }

        public override void Render(Button control, DrawContext context)
        {
            if (context.Theme.Mode != ThemeMode.HighContrast || fault is not (Fault.IsGoneInHighContrast or Fault.HidesOffInHighContrast))
            {
                base.Render(control, context);
            }
            else if (fault == Fault.HidesOffInHighContrast)
            {
                context.Fill(context.Bounds, ThemeColor.Accent);
            }
        }

        protected override void DrawFocus(Button control, DrawContext context)
        {
            if (context.Theme.Mode != ThemeMode.HighContrast || fault != Fault.HidesFocusInHighContrast)
            {
                base.DrawFocus(control, context);
            }
        }
    }
}
