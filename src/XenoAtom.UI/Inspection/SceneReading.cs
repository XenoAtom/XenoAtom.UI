// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Inspection;

/// <summary>Gets the images of the engines for a picture that a tool draws. Those on a GPU come later, from the window thread.</summary>
internal sealed class SceneReading : SceneCollector
{
    private readonly List<Task> _waits = [];

    /// <summary>Gets what ends when each image is there, or <see langword="null"/> when none has to come.</summary>
    public Task? Wait => _waits.Count == 0 ? null : Task.WhenAll(_waits);

    /// <inheritdoc/>
    public override ImageSource? GetImage(SceneRequest request, Size32 size, double scale, TimeSpan time)
    {
        if (request.Drawing.GetSnapshot(request.Version) is { } image)
        {
            return image;
        }

        var slot = request.Drawing.Read(request, size, out var isDone);
        if (slot is not null)
        {
            _waits.Add(isDone);
        }

        return slot;
    }
}
