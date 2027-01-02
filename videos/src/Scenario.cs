// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Videos.Driving;

namespace Videos;

/// <summary>A short video of one part of an app: what it shows, and what a person does in it.</summary>
/// <param name="Name">The name of its file, such as <c>gallery-3d-scene</c>.</param>
/// <param name="Title">A few words for people.</param>
/// <param name="Description">One sentence: what it demonstrates.</param>
/// <param name="App">The sample, such as <c>Gallery</c> for <c>XenoAtom.UI.Demo.Gallery</c>.</param>
/// <param name="PlayAsync">What a person does while the video is recorded. It takes from 5 to 10 seconds.</param>
internal sealed record Scenario(string Name, string Title, string Description, string App, Func<Stage, Task> PlayAsync)
{
    /// <summary>The size of the finished video in pixels.</summary>
    public const int Width = 1920;

    /// <inheritdoc cref="Width"/>
    public const int Height = 1080;

    /// <summary>Gets the arguments of the sample.</summary>
    public string[] Arguments { get; init; } = [];

    /// <summary>Gets the size of the window in its units. With the usual scale of 150 %, the default has exactly the pixels of the video.</summary>
    public (int Width, int Height) Size { get; init; } = (1280, 720);

    /// <summary>Gets a folder in which the sample keeps something, or <see langword="null"/>. It is deleted before each start, so that each video begins in the same way.</summary>
    public string? Folder { get; init; }

    /// <summary>Gets what brings the app into the state in which the video begins. It is not recorded.</summary>
    public Func<Stage, Task>? PrepareAsync { get; init; }
}
