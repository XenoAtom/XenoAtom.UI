// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A path of folders. A press on a part goes there, and F2 writes another path.</summary>
internal static class BreadcrumbSample
{
    public static Visual Create()
    {
        var folder = new State<string?>("/Projects/Melody/drivers");
        return new VStack(
            new Breadcrumb<string>(folder, GetParent, static path => path == "/" ? "Disk" : Path.GetFileName(path))
            {
                Name = "Folder",
                HorizontalAlignment = HorizontalAlignment.Stretch,
                ItemIcon = static path => path == "/" ? Icons.Storage : null,
                PathText = static path => path,
                GoToPath = path =>
                {
                    if (!path.StartsWith('/'))
                    {
                        return Task.FromResult<string?>("A path begins with /.");
                    }

                    folder.Value = path.Length > 1 ? path.TrimEnd('/') : path;
                    return Task.FromResult<string?>(null);
                },
            },
            new Button("Back to the drivers").Click(() => folder.Value = "/Projects/Melody/drivers")) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private static string? GetParent(string path) => path.LastIndexOf('/') switch
    {
        _ when path == "/" => null,
        <= 0 => "/",
        var end => path[..end],
    };
}
