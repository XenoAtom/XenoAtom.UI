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
    UISnapshot Capture(in SnapshotOptions options);

    /// <summary>Gets a visual, or <see langword="null"/> when it is gone.</summary>
    /// <exception cref="NotSupportedException">The application runs in another process.</exception>
    Visual? GetVisual(NodeRef target);

    /// <summary>Gets the visual that has the pointer now, or none. The visuals around it have it too.</summary>
    NodeRef GetPointerTarget(NodeRef window);

    bool Perform(NodeRef target, SemanticActions action, string? value);

    void Send(NodeRef window, in InputEvent input);

    void Resize(NodeRef window, SizeF64 size);

    void SetScale(NodeRef window, double scale);

    void ChangeState(NodeRef window, WindowState state);

    void Activate(NodeRef window);

    void RequestClose(NodeRef window);

    /// <summary>Gets the last frame that the window has shown.</summary>
    Bitmap Capture(NodeRef window);

    /// <summary>Draws the last scene again, with other options.</summary>
    PictureResult Render(in PictureRequest request);
}
