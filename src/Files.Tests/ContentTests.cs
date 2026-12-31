// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Reflection;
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
        var picture = bench.View.Items.Single(static entry => entry.Name == "Wallpaper.jpg");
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
        bench.App.Run(() => Assert.AreEqual("1600 × 900", size.Value));
        bench.App.Run(contents.Dispose);
    }

    /// <summary>A row asks for a small picture and the preview for a large one, while the small one is read. The large one has to stay.</summary>
    [TestMethod]
    public void ALargePictureWhileTheSmallOneIsRead_Stays()
    {
        using var bench = new FilesBench(create: PracticeFiles.CreateSample);
        bench.Open("Downloads");
        var picture = bench.View.Items.Single(static entry => entry.Name == "Wallpaper.jpg");
        using var goesOn = new ManualResetEventSlim();
        var source = DispatchProxy.Create<IFileSource, SlowFirstRead>();
        ((SlowFirstRead)source).Start(bench.Source, goesOn);
        FileContents contents = null!;
        bench.App.Run(() =>
        {
            contents = new FileContents(source, static _ => true);
            _ = contents.Get(picture, FileContents.SmallSide);
        });
        bench.PassUntil(() => ((SlowFirstRead)source).HasBegun);
        bench.App.Run(() => _ = contents.Get(picture, FileContents.LargeSide));
        bench.Pass(.2);
        goesOn.Set();

        bench.PassUntil(() => contents.Waiting == 0);
        bench.App.Run(() => Assert.AreEqual(FileContents.LargeSide, contents.GetKnown(picture)!.Picture!.Width));
        bench.App.Run(contents.Dispose);
    }

    /// <summary>A disk whose first read takes until the test lets it go on.</summary>
    public class SlowFirstRead : DispatchProxy
    {
        private IFileSource _source = null!;
        private ManualResetEventSlim _goesOn = null!;
        private int _count;

        public bool HasBegun => Volatile.Read(ref _count) > 0;

        public void Start(IFileSource source, ManualResetEventSlim goesOn) => (_source, _goesOn) = (source, goesOn);

        protected override object? Invoke(MethodInfo? method, object?[]? arguments)
        {
            if (method!.Name == nameof(IFileSource.OpenRead) && Interlocked.Increment(ref _count) == 1)
            {
                Assert.IsTrue(_goesOn.Wait(TimeSpan.FromSeconds(30)));
            }

            return method.Invoke(_source, arguments);
        }
    }
}
