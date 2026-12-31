// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Tests;

/// <summary>A default value of a struct has texts too, as its annotations say.</summary>
[TestClass]
public sealed class InspectionDefaultTests
{
    [TestMethod]
    public void ADefaultEntry_HasNoText()
    {
        Assert.AreEqual("", default(ChangeEntry).Subject);
        Assert.IsNotNull(default(ChangeEntry).ToString());
    }

    [TestMethod]
    public void ADefaultNode_HasNoText()
    {
        Assert.AreEqual("", default(UINode).Type);
        Assert.IsNotNull(default(UINode).ToString());
    }
}
