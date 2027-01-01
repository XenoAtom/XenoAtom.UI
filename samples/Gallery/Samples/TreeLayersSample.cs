// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>The layers of a picture, as in a design tool. The user drags them above and below each other, hides them and locks them.</summary>
internal static class TreeLayersSample
{
    public static Visual Create()
    {
        var layers = Layer.CreatePicture();
        var tree = new TreeView<Layer, Layer>(layers, static layer => layer, static layer => layer.Layers)
        {
            Name = "Layers",
            ItemText = static layer => layer.Name,
            ItemColor = static layer => layer.IsHidden ? ThemeColor.InkFaint : ThemeColor.Inherited,
            IconContent = static (item, _) => Layer.CreateSmall(item, 16),
            EndContent = static (item, _) => new HStack(
                new Icon(Icons.EyeOff).IsVisible(() => item.Value.IsHidden),
                new Icon(Icons.Lock).IsVisible(() => item.Value.IsLocked)) { Spacing = 8 },
            ItemActions =
            [
                new("Hide", Icons.EyeOff, static layer => layer.IsHidden ^= true) { CheckedWhen = static layer => layer.IsHidden },
                new("Lock", Icons.Lock, static layer => layer.IsLocked ^= true) { CheckedWhen = static layer => layer.IsLocked },
            ],
            Rename = new TreeRename<Layer>(static layer => layer.Name, static (layer, name) => layer.Name = name),
            SelectionMode = SelectionMode.Several,
            ShowsLines = true,
            RowHeight = 28,
            Height = 28 * 10,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

        // What is locked stays where it is, and takes nothing.
        tree.CanMoveItems(static (layer, place) => !layer.IsLocked && place.Parent?.IsLocked != true);
        tree.Expanded.Add([layers[3], layers[4]]);

        var picture = new Canvas
        {
            Name = "Picture",
            Height = 270,
            ShowsAll = true,
            Extent = new RectF64(default, Layer.PictureSize),
            Ground = context => Layer.Draw(layers, context),
            Overlay = context =>
            {
                foreach (var layer in tree.Selection.Keys)
                {
                    context.Outline(layer.Area, 0, 1.5 * context.Hairline, ThemeColor.Accent);
                }
            },
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        return new VStack(picture, tree) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
    }
}
