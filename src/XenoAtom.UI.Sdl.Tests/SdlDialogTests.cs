// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>What SDL gets for a dialog. The check <c>file-dialog</c> shows real ones.</summary>
[TestClass]
public sealed class SdlDialogTests
{
    private static readonly string s_folder = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "somewhere"));

    [TestMethod]
    public void AFolder_EndsWithASeparator()
    {
        Assert.IsNull(SdlDialogs.GetLocation(new FileDialogRequest(), isMacOS: false));
        Assert.IsNull(SdlDialogs.GetLocation(new FileDialogRequest(), isMacOS: true));
        var request = new FileDialogRequest { StartFolder = new FileGrant(s_folder) };
        Assert.AreEqual(s_folder + Path.DirectorySeparatorChar, SdlDialogs.GetLocation(request, isMacOS: false));
        Assert.AreEqual(Path.GetPathRoot(s_folder), SdlDialogs.GetLocation(new FileDialogRequest { StartFolder = new FileGrant(Path.GetPathRoot(s_folder)!) }, isMacOS: false));
    }

    [TestMethod]
    public void AName_NeverLeadsIntoAnotherFolder()
    {
        var request = new FileDialogRequest { Kind = FileDialogKind.Save, SuggestedName = "In/out.txt", StartFolder = new FileGrant(s_folder) };
        Assert.AreEqual(Path.Combine(s_folder, "In-out.txt"), SdlDialogs.GetLocation(request, isMacOS: true));
        Assert.AreEqual("In-out.txt", SdlDialogs.GetLocation(request with { StartFolder = null }, isMacOS: false));

        // macOS would write into the folder in which the program was started.
        Assert.IsTrue(Path.IsPathFullyQualified(SdlDialogs.GetLocation(request with { StartFolder = null }, isMacOS: true)!) || Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments).Length == 0);
    }

    [TestMethod]
    [DataRow("png;jpg", "png", "jpg")]
    [DataRow("png;tar.gz", ".png", "*.tar.gz")]
    [DataRow("*", "*")]
    [DataRow("*")]
    public void Endings_HaveNoDot(string expected, params string[] extensions) => Assert.AreEqual(expected, SdlDialogs.GetPattern(new FileDialogFilter("Files", [.. extensions])));
}
