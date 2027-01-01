// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Pictures;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A wall where each picture keeps its shape.</summary>
internal static class TileSample
{
    public static Visual Create()
    {
        BindableList<SamplePhoto> photos =
            [.. SamplePhoto.All.Reverse()];
        return new TileView<SamplePhoto, string>(
            photos,
            static p => p.Path)
        {
            ItemContent = static (p, _) =>
                new Image()
                .Fit(ImageFit.Cover)
                .Path(() => p.Value.Path)
                .Name(() => p.Value.Description),
            Name = "Photo wall",
            ItemText = static p => p.Name,
            ItemShape = static p => p.Shape,
            TilePadding = default,
            Spacing = 3,
            RowHeight = 100,
            Height = 300,
        };
    }
}
