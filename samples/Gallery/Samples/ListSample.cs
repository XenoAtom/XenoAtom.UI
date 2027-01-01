// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Files of which somebody can select some, and remove them.</summary>
internal static class ListSample
{
    private sealed record TakeFile(int Number, int Seconds, bool IsGood);

    public static Visual Create()
    {
        var files = new BindableList<TakeFile>(Enumerable.Range(1, 5000).Select(static i => new TakeFile(i, 20 + (i * 37 % 200), i % 7 != 0)));
        var selected = new ItemSelection<int>();
        var list = new ListView<TakeFile, int>(files, static file => file.Number)
        {
            ItemContent = static (file, _) => new HStack(
                new Lamp().State(() => file.Value.IsGood ? LampState.Ok : LampState.Fault).Text(() => file.Value.IsGood ? "Good" : "Clipped"),
                new TextBlock(() => $"Take {file.Value.Number}").Grow(1),
                new TextBlock(() => $"{file.Value.Seconds / 60}:{file.Value.Seconds % 60:00}").Color(ThemeColor.InkSoft)) { Spacing = 12 },
            Name = "Takes",
            ItemText = static file => $"Take {file.Number}",
            SelectionMode = SelectionMode.Several,
            Selection = selected,
            EmptyContent = static () => new TextBlock("No takes any more").Color(ThemeColor.InkSoft),
            Height = 220,
        };

        void RemoveSelected()
        {
            for (var i = files.Count - 1; i >= 0; i--)
            {
                if (selected.Contains(files[i].Number))
                {
                    files.RemoveAt(i);
                }
            }

            selected.Clear();
        }

        return new VStack(
            new Plate(list) { Padding = new InsetsF64(4) },
            new HStack(
                new Button("Remove").IsEnabled(() => !selected.IsEmpty && files.Count > 0).Click(RemoveSelected),
                new TextBlock(() => $"{files.Count} takes").Color(ThemeColor.InkSoft)) { Spacing = 12 }) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
    }
}
