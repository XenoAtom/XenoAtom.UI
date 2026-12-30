// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Each control of today does what each control must.</summary>
[TestClass]
public sealed class ControlContractTests
{
    [TestMethod]
    public void Button() => ControlContract.Verify(
        static probe => new Button("Save").OnClicked(probe.Acted),
        new ContractOptions { Change = static visual => ((Button)visual).Kind = ((Button)visual).Kind == ButtonKind.Normal ? ButtonKind.Primary : ButtonKind.Normal });

    [TestMethod]
    public void TextBlock() => ControlContract.Verify(static () => new TextBlock("Text"));

    [TestMethod]
    public void TextBox() => ControlContract.Verify(static () => new TextBox { Name = "Host" });

    [TestMethod]
    public void PasswordBox() => ControlContract.Verify(static () => new PasswordBox { Name = "Password" });

    [TestMethod]
    public void ScrollViewer_WithAText() => ControlContract.Verify(static () => new ScrollViewer(new Probe(200, 600)) { Height = 100, Name = "Log" });

    [TestMethod]
    public void ScrollViewer_WithControls() => ControlContract.Verify(static () => new ScrollViewer(new VStack([.. Enumerable.Range(0, 12).Select(static i => new Button($"Row {i}"))])) { Height = 100 });

    [TestMethod]
    public void Panels()
    {
        ControlContract.Verify(static () => new HStack(new Button("One"), "Text", new Button("Two")) { Spacing = 4 });
        ControlContract.Verify(static () => new Plate(new VStack("Text", new Button("Go"))));
    }
}
