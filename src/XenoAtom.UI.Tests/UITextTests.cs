// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>A text that is written into memory which is used again.</summary>
[TestClass]
public sealed class UITextTests
{
    [TestMethod]
    [Timeout(20_000, CooperativeCancellation = false)]
    public void UIText_CanBeGivenMore_HoweverItBegan()
    {
        var text = default(UIText);
        text.AppendLiteral("a");
        text.AppendFormatted(12);
        Assert.AreEqual("a12", text.ToString());
        text.Dispose();
        Assert.AreEqual("", text.ToString());

        text = "words";
        text.AppendFormatted(7, 3);
        text.AppendLiteral(" more");
        Assert.AreEqual("words  7 more", text.ToString());
        text.Dispose();
    }
}
