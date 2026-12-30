// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>What the frames of a window cost in some time. See <see cref="FrameLog.GetStatistics"/>.</summary>
/// <remarks>A window with nothing to show draws no frames, so all numbers can be 0.</remarks>
public readonly record struct FrameStatistics
{
    /// <summary>
    /// Gets the number of frames that the window system has taken. A scene can have more than one: something in it moves, or a popup has a window of its own, which has frames of its own.
    /// </summary>
    public int Frames { get; init; }

    /// <summary>Gets the number of frames that were drawn, but could not be shown, for example because the window was minimized or has changed meanwhile.</summary>
    public int HiddenFrames { get; init; }

    /// <summary>
    /// Gets the time between two frames of the display, or <see langword="null"/> when nobody knows it. The window system tells it when something moves by
    /// itself.
    /// </summary>
    public TimeSpan? RefreshInterval { get; init; }

    /// <summary>
    /// Gets the number of frames that took longer than the display waits between two frames, on the window thread or on the GPU, or <see langword="null"/> when nobody knows it. When the display
    /// has changed meanwhile, each frame counts with the time that was right for it.
    /// </summary>
    public int? LateFrames { get; init; }

    /// <summary>
    /// Gets the number of pictures of the display that showed an old frame while something moved that needed a new one, or <see langword="null"/> when nobody knows how often the
    /// display shows one. A person sees each of them as a jerk.
    /// </summary>
    public int? MissedFrames { get; init; }

    /// <summary>
    /// Gets the number of frames in which a list was scrolled so far that its rows were not there yet. The list shows the last rows that it has until the next ones are there, so a person sees it stop for a moment.
    /// </summary>
    public int FramesWithoutRows { get; init; }

    /// <summary>
    /// Gets the time from an input to the picture that it has changed, for the first input that each picture answers. It counts the inputs that have changed something.
    /// </summary>
    public TimeDistribution InputTime { get; init; }

    /// <summary>
    /// Gets the same time for the newest input that each picture answers. While the user drags something, this is how old the place is that the window shows. What the display needs is in
    /// it only when the window system tells it.
    /// </summary>
    public TimeDistribution NewestInputTime { get; init; }

    /// <summary>
    /// Gets the time from when the window system had a frame until the display showed it, or <see langword="null"/> when the window system does not tell it. A compositor needs a part of it,
    /// and frames that wait for each other make it longer.
    /// </summary>
    public TimeDistribution? DisplayTime { get; init; }

    /// <summary>Gets the way of the newest input to its picture, or <see langword="null"/> when there was none.</summary>
    public InputTiming? LastInput { get; init; }

    /// <summary>Gets the group that took the longest time to record, or <see langword="null"/> when none was recorded.</summary>
    public RecordedGroup? SlowestGroup { get; init; }

    /// <summary>Gets the number of garbage collections in the process since the first scene of this time.</summary>
    public int Collections { get; init; }

    /// <summary>Gets how long they have stopped all threads together.</summary>
    public TimeSpan PauseTime { get; init; }

    /// <summary>Gets whether more has happened in this time than the log keeps. The newest 1,000 frames and scenes count then, and the older ones are missing.</summary>
    public bool IsCut { get; init; }

    /// <summary>Gets the time of the frames on the window thread: <see cref="DrawTime"/> and <see cref="PresentTime"/> together.</summary>
    public TimeDistribution FrameTime { get; init; }

    /// <summary>Gets the time for putting the pictures of the scene together.</summary>
    public TimeDistribution DrawTime { get; init; }

    /// <summary>Gets the time in the window system, which draws the frame and shows it. When it waits for the display, this counts too.</summary>
    public TimeDistribution PresentTime { get; init; }

    /// <summary>
    /// Gets the time of the GPU for the frames, or <see langword="null"/> when nobody knows it: there is no GPU, or it cannot measure. It works while the window thread goes on, so it is no
    /// part of <see cref="FrameTime"/>. It is known some frames later.
    /// </summary>
    public TimeDistribution? GpuTime { get; init; }

    /// <summary>
    /// Gets what the renderer did for the frames of this time together, or <see langword="null"/> when the window system does not tell it. When a frame of the app also has another picture
    /// of the overlay, that is in it.
    /// </summary>
    public DrawStatistics? Drawings { get; init; }

    /// <summary>
    /// Gets what it did for the newest frame in which something was drawn, or <see langword="null"/> when there was none, or when the window system does not tell it. A frame in which the
    /// overlay has another picture too is left out.
    /// </summary>
    public DrawStatistics? LastDrawing { get; init; }

    /// <summary>Gets what the renderer did for all frames together since the start of the log.</summary>
    public DrawStatistics AllDrawings { get; init; }

    /// <summary>Gets what the renderer kept after the newest frame in which something was drawn, or <see langword="null"/> when nobody knows it.</summary>
    public RendererMemory? RendererMemory { get; init; }

    /// <summary>Gets the number of scenes that the UI thread has made.</summary>
    public int Scenes { get; init; }

    /// <summary>Gets the number of scenes that were never drawn, because a newer one came first.</summary>
    public int ReplacedScenes { get; init; }

    /// <summary>Gets the time of the updates on the UI thread. See <see cref="UpdateStatistics.Time"/>.</summary>
    public TimeDistribution UpdateTime { get; init; }

    /// <summary>Gets the newest update, or <see langword="null"/> when there was none.</summary>
    public UpdateStatistics? LastUpdate { get; init; }

    /// <summary>
    /// Gets the counts, the time and the memory of all updates together since the start of the log, also of those that have changed no picture and made no
    /// scene. <see cref="UpdateStatistics.Scene"/> is the newest scene, or 0 when there was none.
    /// </summary>
    public UpdateStatistics AllUpdates { get; init; }

    /// <summary>Gets the number of scenes that the UI thread has made since the start of the log.</summary>
    public long AllScenes { get; init; }

    /// <summary>Gets the managed memory that the UI thread allocated for all updates, in bytes.</summary>
    public long AllocatedByUpdates { get; init; }

    /// <summary>Gets the managed memory that the window thread allocated for all frames, in bytes. The window system of the application is part of it.</summary>
    public long AllocatedByFrames { get; init; }
}
