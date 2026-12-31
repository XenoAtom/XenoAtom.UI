// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Tests;

/// <summary>A filter that exists can be shown.</summary>
[TestClass]
public sealed class FileDialogFilterTests
{
    [TestMethod]
    public void WithoutEndings_ItIsForAllFiles() => Assert.IsTrue(new FileDialogFilter("All files", default).Extensions.IsEmpty);

    [TestMethod]
    [DataRow("")]
    [DataRow(null)]
    public void ItHasAName(string? name) => Assert.Throws<ArgumentException>(() => new FileDialogFilter(name!, ["png"]));
}
