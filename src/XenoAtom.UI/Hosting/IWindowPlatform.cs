// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>
/// A window system: it creates windows, waits for events and shows frames. The framework knows none, and an application names the one that it wants.
/// </summary>
/// <remarks>
/// All members except <see cref="Wake"/> are called on one thread, the window thread. No code of the application runs there. The first call is
/// <see cref="Start"/>, and only after it the other members are used.
/// </remarks>
public interface IWindowPlatform : IDisposable
{
    /// <summary>Gets what this window system can do. It is read once, after <see cref="Start"/>.</summary>
    PlatformFeatures Features { get; }

    /// <summary>Gets the clipboard, or <see langword="null"/> when there is none.</summary>
    IPlatformClipboard? Clipboard => null;

    /// <summary>Gets the dialogs of the system for files, or <see langword="null"/> when there are none.</summary>
    IPlatformDialogs? Dialogs => null;

    /// <summary>Gets what opens a link or a file with another application, or <see langword="null"/> when nothing does.</summary>
    IPlatformLauncher? Launcher => null;

    /// <summary>Gets the trash, or <see langword="null"/> when there is none.</summary>
    IPlatformTrash? Trash => null;

    /// <summary>Gets the pipette that takes a color from the screen, or <see langword="null"/> when there is none.</summary>
    IPlatformColorSampler? ColorSampler => null;

    /// <summary>
    /// Gets the id and the folders of the application, where the system gives them, or <see langword="null"/>. It is read once, after <see cref="Start"/>.
    /// </summary>
    AppIdentity? Identity => null;

    /// <summary>Gets what draws the frames, or <see langword="null"/> while nobody knows it. It can change while the application runs. Any thread can read it.</summary>
    GraphicsInfo? Graphics => null;

    /// <summary>
    /// Connects the windows with the screen readers of the system. It is called at most once, before <see cref="Start"/>. An application uses a method of the
    /// package with the bridge, such as <c>WithScreenReaders</c>.
    /// </summary>
    /// <param name="bridge">The bridge.</param>
    /// <exception cref="NotSupportedException">This window system cannot do it.</exception>
    void UseScreenReaders(IScreenReaderBridge bridge) => throw new NotSupportedException($"{GetType().Name} does not connect its windows with screen readers.");

    /// <summary>
    /// Gives the start of the application to one that runs already, when the application wants only one process. It is called once, before <see cref="Start"/>.
    /// </summary>
    /// <param name="info">What the application says about itself.</param>
    /// <returns>Whether the other one has taken it. Then <c>Application.Run</c> returns at once.</returns>
    /// <exception cref="InvalidOperationException">The application needs an id for this.</exception>
    bool GivesStartAway(ApplicationInfo info) => false;

    /// <summary>Starts the window system on the window thread. It is called once, before the first window and before the application runs.</summary>
    /// <param name="sink">What the platform tells about the application. It can be called from here on.</param>
    void Start(IPlatformSink sink);

    /// <summary>Creates a window. It can stay hidden until its first frame. This method never waits, also when there is no screen yet.</summary>
    /// <param name="request">What the application asks for.</param>
    /// <param name="sink">What the platform tells about the window. It is called in <see cref="Wait"/>, and never in this method.</param>
    /// <returns>The window.</returns>
    /// <remarks>An exception does not end the window thread: the application gets it on its own thread, and the window is closed.</remarks>
    IPlatformWindow Create(in WindowRequest request, IWindowSink sink);

    /// <summary>
    /// Waits for an event, handles all that are there, and returns. It also returns after a <see cref="Wake"/>, and at once when that came before.
    /// </summary>
    /// <param name="mayBlock">Whether to wait. Otherwise only what is there already is handled.</param>
    void Wait(bool mayBlock);

    /// <summary>
    /// Ends a <see cref="Wait"/>, the next one when none runs. Any thread can call it, also before <see cref="Start"/>. It never waits for the window thread, because that one can
    /// wait for the caller.
    /// </summary>
    void Wake();
}
