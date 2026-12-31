// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What values say that nobody has filled.</summary>
[TestClass]
public sealed class EmptyValueTests
{
    [TestMethod]
    public void DefaultOfTrashResult_IsNoFileThatHasMoved() => Assert.IsFalse(default(TrashResult).IsMoved);

    [TestMethod]
    public void DefaultOfClipboardFiles_HasNoFiles() => Assert.IsEmpty(default(ClipboardFiles).Files);

    [TestMethod]
    public void DragData_TakesOnlyWhatATargetFinds()
    {
        var exception = Assert.ThrowsExactly<ArgumentException>(static () => new DragData(Guid.Empty));
        Assert.Contains("Guid", exception.Message);
        Assert.ThrowsExactly<ArgumentException>(static () => new DragData("A text", 12));
        Assert.AreEqual("A text", new DragData("A text", new List<int>()).Find<string>());
    }
}
