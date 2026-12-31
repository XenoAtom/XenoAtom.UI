// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>What a platform tells about the whole application, and what it can ask. The framework implements it, and the platform calls it on the window thread, except <see cref="Post"/>.</summary>
public interface IPlatformSink
{
    /// <summary>Gets what the application says about itself.</summary>
    ApplicationInfo Application { get; }

    /// <summary>
    /// Gets the clock of the application. The times of <see cref="FrameTiming"/> and of input come from it, see <see cref="ApplicationInfo.GetTime"/>.
    /// </summary>
    TimeProvider TimeProvider { get; }

    /// <summary>The system ends the application. All windows close without a question, and <c>Application.Run</c> returns.</summary>
    void Stopping();

    /// <summary>The user has changed how all applications should look or behave. The platform also calls it at its start, when it knows the settings.</summary>
    /// <param name="settings">All settings.</param>
    void SettingsChanged(in SystemSettings settings);

    /// <summary>The user opens something with the application, or has started it again. The platform can call it from its start on.</summary>
    /// <param name="request">What to open.</param>
    void Activated(in ActivationRequest request)
    {
    }

    /// <summary>
    /// Does what is there to do on the window thread, such as frames. The application does this itself each time <see cref="IWindowPlatform.Wait"/> comes back. The platform
    /// calls it only in the middle of <see cref="IWindowPlatform.Wait"/>, while the system runs a loop of its own there, as macOS does while a menu is open.
    /// </summary>
    /// <returns>Whether there is more to do at once.</returns>
    bool Turn() => false;

    /// <summary>
    /// Runs something with the application on its UI thread, such as what connects an agent that the system has let in. Before the application is there it waits, and after the end nothing
    /// runs any more. Any thread can call it.
    /// </summary>
    /// <param name="action">What to do. An error in it is one of the application, as in <see cref="Application.Failed"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is <see langword="null"/>.</exception>
    void Post(Action<Application> action)
    {
    }
}
