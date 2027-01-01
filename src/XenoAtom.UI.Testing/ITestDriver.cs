// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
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

    WindowProgress GetProgress(NodeRef window);

    bool Perform(NodeRef target, SemanticActions action, string? value);

    /// <summary>Gets what is in some cells of a grid, or <see langword="null"/> when the visual is none.</summary>
    CellTexts? GetCells(NodeRef target, CellRange range);

    /// <summary>Moves the pointer.</summary>
    void MovePointer(NodeRef window, PointF64 place);

    /// <summary>Presses a button of the pointer where it is, and lets it go, as often as the count says.</summary>
    void Click(NodeRef window, PointF64 place, PointerButton button, int count);

    /// <summary>Presses the left button, moves the pointer in some steps, and lets the button go.</summary>
    void Drag(NodeRef window, PointF64 start, PointF64 end);

    /// <summary>Gets whether a button of the pointer is held down.</summary>
    bool IsPointerDown { get; }

    /// <summary>Moves the pointer to the place before a character of the text that a visual shows.</summary>
    /// <exception cref="TestFailedException">The visual has no such text.</exception>
    void MovePointerToText(NodeRef target, int index);

    /// <summary>Gets where a place in another window is, seen from a window.</summary>
    /// <exception cref="TestFailedException">Nobody knows where the windows are.</exception>
    PointF64 GetPlace(NodeRef window, NodeRef other, PointF64 place);

    /// <summary>Turns the wheel.</summary>
    void Wheel(NodeRef window, PointF64 place, double x, double y);

    void Resize(NodeRef window, SizeF64 size);

    void SetScale(NodeRef window, double scale);

    void ChangeState(NodeRef window, WindowState state);

    void Activate(NodeRef window);

    void RequestClose(NodeRef window);

    /// <summary>Gets the last frame that the window has shown, or <see langword="null"/> when something of a secret can be in it.</summary>
    Bitmap? Capture(NodeRef window);

    /// <summary>Draws the last scene again, with other options.</summary>
    PictureResult Render(in PictureRequest request);
}
