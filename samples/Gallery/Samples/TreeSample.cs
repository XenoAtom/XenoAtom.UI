// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Folders that are read when somebody opens them. The server answers only the second time.</summary>
internal static class TreeSample
{
    private sealed class Folder(string name, Func<CancellationToken, Task<IReadOnlyList<Folder>>>? read = null)
    {
        public string Name { get; set; } = name;

        public LazyItems<Folder>? Children { get; } = read is null ? null : new LazyItems<Folder>(read);
    }

    public static Visual Create()
    {
        var hasFailed = false;
        var folders = new BindableList<Folder>(
        [
            new Folder("Projects", static token => ReadAsync(token, new Folder("Melody", static token => ReadAsync(token, new Folder("apps"), new Folder("drivers"))), new Folder("Drawing"))),
            new Folder("Server", async token =>
            {
                await Task.Delay(600, token);
                if (!hasFailed)
                {
                    hasFailed = true;
                    throw new IOException("The server does not answer");
                }

                return [new Folder("Backups"), new Folder("Shared")];
            }),
            new Folder("Trash"),
        ]);
        return new Plate(new TreeView<Folder, Folder>(folders, static folder => folder, static folder => folder.Children)
        {
            Name = "Folders",
            ItemText = static folder => folder.Name,
            ItemIcon = static folder => folder.Name == "Trash" ? Icons.Trash : Icons.Folder,
            Height = 220,
        }) { Padding = new InsetsF64(4) };
    }

    private static async Task<IReadOnlyList<Folder>> ReadAsync(CancellationToken token, params Folder[] folders)
    {
        await Task.Delay(400, token);
        return folders;
    }
}
