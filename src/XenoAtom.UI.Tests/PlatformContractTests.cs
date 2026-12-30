// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The window system of a test does what each one has to do, with each of its features on and off.</summary>
[TestClass]
public sealed class PlatformContractTests
{
    private static IEnumerable<string> Names => PlatformTests.Names;

    [TestMethod]
    [DynamicData(nameof(Names))]
    public void TestPlatform_DoesWhatItMust(string name)
    {
        Run(PlatformFeatures.None);
        Run(TestPlatform.AllFeatures);
        foreach (var feature in Enum.GetValues<PlatformFeatures>())
        {
            Run(TestPlatform.AllFeatures & ~feature);
        }

        void Run(PlatformFeatures features)
        {
            var clock = new TestClock();
            PlatformTests.Run(name, () => new TestPlatform(new TestOptions { Features = features, Scale = 1.25 }, clock), clock, time => clock.MoveTo(clock.Now + time));
        }
    }

    [TestMethod]
    public void AnUnknownName_IsAnError() => Assert.ThrowsExactly<ArgumentException>(() => PlatformTests.Run("nothing", () => throw new InvalidOperationException()));
}
