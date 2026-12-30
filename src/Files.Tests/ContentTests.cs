// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using Files.Sources;
using XenoAtom.Reactive;

namespace Files.Tests;

/// <summary>The small pictures of the files, which are read when somebody sees them.</summary>
[TestClass]
public sealed class ContentTests
{
    /// <summary>A run does not follow a value that it has made itself, and the first question for a file makes one.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhoAsksFirst_HearsOfThePicture(bool isKnownOnly)
    {
        using var bench = new FilesBench(create: PracticeFiles.CreateSample);
        bench.Open("Downloads");
        var picture = bench.View.Items.Single(static entry => entry.Name == "Wallpaper.png");
        FileContents contents = null!;
        Computed<string?> size = null!;
        bench.App.Run(() =>
        {
            contents = new FileContents(bench.Source, static _ => true);
            size = new Computed<string?>(() => (isKnownOnly ? contents.GetKnown(picture) : contents.Get(picture, FileContents.SmallSide))?.Detail);
            Assert.IsNull(size.Value);
            if (isKnownOnly)
            {
                _ = contents.Get(picture, FileContents.SmallSide);
            }
        });

        bench.PassUntil(() => contents.Waiting == 0);
        bench.App.Run(() => Assert.AreEqual("1600 × 1000", size.Value));
        bench.App.Run(contents.Dispose);
    }
}
