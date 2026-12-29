// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>What a platform tells about the whole application, and what it can ask. The framework implements it, and the platform calls it on the window thread.</summary>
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

    /// <summary>The application was started again, or with a file.</summary>
    /// <param name="request">What it should do.</param>
    void Activated(in ActivationRequest request)
    {
    }
}
