// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace XenoAtom.UI.Tests;

/// <summary>Compares the samples of a page in <c>doc/</c> with the test that compiles them.</summary>
internal static class PageCode
{
    /// <summary>Verifies that each sample of a page is in the file of the test.</summary>
    /// <param name="page">The name of the page.</param>
    /// <param name="file">The file of the test.</param>
    public static void Verify(string page, [CallerFilePath] string file = "")
    {
        var code = Squeeze(File.ReadAllText(file));
        var text = File.ReadAllText(Path.Combine(Path.GetDirectoryName(file)!, "..", "..", "doc", page));
        var samples = text.Split("```csharp").Skip(1).Select(static part => part[..part.IndexOf("```", StringComparison.Ordinal)]).ToArray();
        Assert.IsNotEmpty(samples);
        foreach (var sample in samples)
        {
            Assert.Contains(Squeeze(sample), code, StringComparison.Ordinal, sample);
        }

        static string Squeeze(string text) => string.Concat(text.Where(static character => !char.IsWhiteSpace(character)));
    }
}
