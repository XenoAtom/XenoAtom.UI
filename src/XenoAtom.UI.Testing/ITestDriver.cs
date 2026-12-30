// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Testing;

/// <summary>
/// The way to the application. <see cref="TestScope"/>, <see cref="TestWindow"/> and <see cref="TestNode"/> use nothing else, so they do not know where
/// it runs. Each method that changes something returns when the application is quiet.
/// </summary>
internal interface ITestDriver
{
    /// <summary>Runs the application until it is quiet.</summary>
    void Turn();

    UISnapshot Capture(in SnapshotOptions options);

    /// <summary>Gets a visual, or <see langword="null"/> when it is gone.</summary>
    /// <exception cref="NotSupportedException">The application runs in another process.</exception>
    Visual? GetVisual(NodeRef target);

    /// <summary>Gets the innermost visual that has the pointer now, or none.</summary>
    NodeRef GetPointerTarget(NodeRef window);

    /// <summary>
    /// Gets whether the pointer is over a visual or over one in it. A menu or a dialog that belongs to a visual lies above it, and is not in it.
    /// </summary>
    bool HasPointer(NodeRef target);

    /// <summary>Gets whether a visual and all around it can be seen, wherever they are.</summary>
    bool IsShown(NodeRef target);

    /// <summary>Gets whether a visual and all around it can be used.</summary>
    bool IsEnabled(NodeRef target);

    WindowState GetState(NodeRef window);

    bool Perform(NodeRef target, SemanticActions action, string? value);

    /// <summary>Gives an event to a window. When the event before it has closed the window, nothing gets it.</summary>
    void Send(NodeRef window, in InputEvent input);

    void Resize(NodeRef window, SizeF64 size);

    void SetScale(NodeRef window, double scale);

    void ChangeState(NodeRef window, WindowState state);

    void Activate(NodeRef window);

    void RequestClose(NodeRef window);

    /// <summary>Gets whether something of a secret can be in the last frame of a window, also in a picture that fades.</summary>
    bool HasSecret(NodeRef window);

    /// <summary>Gets the last frame that the window has shown.</summary>
    Bitmap Capture(NodeRef window);

    /// <summary>Draws the last scene again, with other options.</summary>
    PictureResult Render(in PictureRequest request);
}
