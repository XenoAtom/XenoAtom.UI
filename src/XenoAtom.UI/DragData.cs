// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>What the user drags. A function given to <see cref="DragDropFluent"/> creates it when a drag begins.</summary>
public sealed class DragData
{
    private readonly object[] _contents;

    /// <summary>Initializes a new instance of the <see cref="DragData"/> class.</summary>
    /// <param name="contents">
    /// What is dragged, such as an item of the app or a <see cref="FileList"/>. Several say the same in different ways: a target takes the first one that it knows.
    /// </param>
    /// <exception cref="ArgumentException">There is none, or one of them is <see langword="null"/>.</exception>
    public DragData(params ReadOnlySpan<object> contents)
    {
        if (contents.IsEmpty || contents.Contains(null!))
        {
            throw new ArgumentException("A drag has at least one content, and none is null.", nameof(contents));
        }

        _contents = contents.ToArray();
    }

    /// <summary>Gets what a target can do with it. By default it moves or copies.</summary>
    /// <remarks>A drop is only an answer of the user. The app copies, moves and removes itself.</remarks>
    public DropEffect Allowed { get; init; } = DropEffect.Copy | DropEffect.Move;

    /// <summary>Gets the short text beside the pointer, or <see langword="null"/> for the one of a text or of files.</summary>
    public string? Text { get; init; }

    /// <summary>Gets the visual beside the pointer, or <see langword="null"/> for one with <see cref="Text"/>. It is in no window yet.</summary>
    public Visual? Picture { get; init; }

    /// <summary>
    /// Gets what is called once at the end, after the drop: with what the target has done, or with <see cref="DropEffect.None"/> when the user has canceled or nobody has taken it.
    /// </summary>
    public Action<DropEffect>? Ended { get; init; }

    /// <summary>Finds what a target knows.</summary>
    /// <typeparam name="T">The type that it knows.</typeparam>
    /// <returns>The first content of this type, or <see langword="null"/>.</returns>
    public T? Find<T>()
        where T : class
    {
        foreach (var content in _contents)
        {
            if (content is T found)
            {
                return found;
            }
        }

        return null;
    }
}
