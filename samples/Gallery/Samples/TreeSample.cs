// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Folders that are read when somebody opens them. One of them does not answer the first time, and its row has a button to try again.</summary>
internal static class TreeSample
{
    private sealed class Folder(string name, string? size, LazyItems<Folder>? items = null)
    {
        public Folder(string name, Func<CancellationToken, Task<IReadOnlyList<Folder>>> read) : this(name, null, new LazyItems<Folder>(read))
        {
        }

        public string Name => name;

        public string? Size => size;

        public LazyItems<Folder>? Items => items;
    }

    public static Visual Create()
    {
        var time = Application.Current.TimeProvider;
        var hasFailed = false;
        var folders = new BindableList<Folder>(
        [
            new("Photos", token => ReadAsync(token,
                new("2026, Norway", token => ReadAsync(token, new("fjord.raw", "48 MB"), new("rain.jpg", "6 MB"))),
                new("2025, Alps", token => ReadAsync(token, new("hut.raw", "44 MB"), new("summit.jpg", "7 MB"))),
                new("cover.png", "2 MB"))),
            new("Backups", async token =>
            {
                await Task.Delay(TimeSpan.FromSeconds(.6), time, token);
                if (!hasFailed)
                {
                    hasFailed = true;
                    throw new IOException("The server does not answer");
                }

                return [new("Friday", "3.1 GB"), new("Thursday", "3.0 GB"), new("Wednesday", "3.0 GB")];
            }),
            new("Music", token => ReadAsync(token, new("take-1.wav", "62 MB"), new("take-2.wav", "59 MB"))),
            new("budget.csv", "18 KB"),
            new("readme.md", "2 KB"),
        ]);
        var tree = new TreeView<Folder, Folder>(folders, static folder => folder, static folder => folder.Items)
        {
            Name = "Folders",
            ItemText = static folder => folder.Name,
            ItemIcon = static folder => folder.Items is null ? FileIcons.Get(folder.Name) : Icons.Folder,
            ItemEnd = static folder => folder.Size,
            RowHeight = 28,
            Height = 28 * 9,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        tree.Expanded.Add([folders[0], folders[1]]);
        return tree;

        async Task<IReadOnlyList<Folder>> ReadAsync(CancellationToken token, params Folder[] items)
        {
            await Task.Delay(TimeSpan.FromSeconds(.4), time, token);
            return items;
        }
    }
}
