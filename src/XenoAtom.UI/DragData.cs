// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>What the user drags. A function given to <see cref="DragDropFluent"/> creates it when a drag begins.</summary>
public sealed class DragData
{
    private readonly object[] _contents;

    /// <summary>Initializes a new instance of the <see cref="DragData"/> class.</summary>
    /// <param name="content">What is dragged, such as an item of the app or a <see cref="FileList"/>. An array is one content.</param>
    /// <param name="others">Others that say the same in another way: a target takes the first one that it knows.</param>
    /// <exception cref="ArgumentNullException"><paramref name="content"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">One of the <paramref name="others"/> is <see langword="null"/>, or a content is a value type, which <see cref="Find"/> cannot give to a target.</exception>
    public DragData(object content, params ReadOnlySpan<object> others)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (others.Contains(null!))
        {
            throw new ArgumentException("No content is null.", nameof(others));
        }

        _contents = [content, .. others];
        if (Array.Find(_contents, static content => content is ValueType) is { } value)
        {
            throw new ArgumentException($"A target finds only objects of classes, and {value.GetType().Name} is a value type. Drag an object that has it.", nameof(content));
        }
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
    /// <remarks>
    /// After Cut it is called when the paste has taken it, or with <see cref="DropEffect.None"/> when something else comes into the clipboard first. Nothing calls it for a copy, which can be
    /// pasted again and again.
    /// </remarks>
    public Action<DropEffect>? Ended { get; init; }

    /// <summary>Gets or sets which rows of a list these are, or <see langword="null"/> for something else.</summary>
    internal DragDrop.DraggedRows? Rows { get; set; }

    /// <summary>Gets what creates the picture in each window over which the pointer comes, or <see langword="null"/> for <see cref="Picture"/> on a small plate.</summary>
    internal Func<DragDrop.DragOverlay>? CreateOverlay { get; init; }

    /// <summary>Gets the visual that hears of each move first, wherever the pointer is in its window, or <see langword="null"/> for the one below the pointer.</summary>
    internal Visual? Target { get; init; }

    /// <summary>Gets what creates the picture in each window over which the pointer comes, or <see langword="null"/> for <see cref="Picture"/> on a small plate.</summary>
    internal Func<DragDrop.DragOverlay>? CreateOverlay { get; init; }

    /// <summary>Gets the visual that hears of each move first, wherever the pointer is in its window, or <see langword="null"/> for the one below the pointer.</summary>
    internal Visual? Target { get; init; }

    /// <summary>Gets who hears of it when nobody below the pointer takes it, also outside of all windows, or <see langword="null"/>.</summary>
    internal DragDrop.IDragOutside? Outside { get; init; }

    /// <summary>Gets or sets the texts of the rows, one on each line, for the clipboard when no content is a text.</summary>
    internal string? RowsText { get; set; }

    /// <summary>Gets or sets the text beside the pointer when neither the app nor the contents have one.</summary>
    internal string? DefaultText { get; set; }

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
