// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Docs.Tests;

/// <summary>A file with what the code of many pages uses and does not show: first the names for all of them, then those for one page below <c>// only for: path</c>.</summary>
internal static class GivenFile
{
    private const string OnlyFor = "// only for: ";

    public static (DocPage Shared, Dictionary<string, PageCode> Own) Read(string path)
    {
        var own = new Dictionary<string, PageCode>();
        var lines = Repository.Read(path).Split('\n');
        var starts = lines.Index().Where(static line => line.Item.StartsWith(OnlyFor, StringComparison.Ordinal)).Select(static line => line.Index).Append(lines.Length).ToArray();
        foreach (var (start, end) in starts.Zip(starts.Skip(1)))
        {
            own.Add(lines[start][OnlyFor.Length..], new PageCode(start + 1, string.Join('\n', lines[start..end])));
        }

        return (new DocPage(path, [], [new PageCode(1, string.Join('\n', lines[..starts[0]]))]), own);
    }
}
