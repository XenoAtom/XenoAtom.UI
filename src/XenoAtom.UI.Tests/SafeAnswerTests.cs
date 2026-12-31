// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Tests;

/// <summary>Escape never means an answer of a dialog that nobody has called safe.</summary>
[TestClass]
public sealed class SafeAnswerTests
{
    [TestMethod]
    public void SeveralButtons_NeedASafeOne()
    {
        var exception = Assert.ThrowsExactly<ArgumentException>(static () => new Dialog("Save the changes?", null, DialogButton.Save, DialogButton.Discard));
        Assert.Contains("Escape", exception.Message);
        Assert.Contains("DialogButton.Cancel", exception.Message);
        _ = new Dialog("Save the changes?", null, DialogButton.Save, DialogButton.Discard, DialogButton.Cancel);
        _ = new Dialog("Remove it?", null, new DialogButton("Remove") { IsDangerous = true }, new DialogButton("Keep") { IsSafe = true });
    }

    [TestMethod]
    public void OneButton_IsTheAnswer()
    {
        _ = new Dialog("Done", null, new DialogButton("Close"));
        _ = new Dialog("Done", null);
    }
}
