// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Metal;

namespace XenoAtom.UI.Sdl;

/// <summary>The window systems for Windows, macOS and Linux. An application names the one that it wants, and only what this one needs is in the program.</summary>
/// <remarks>
/// <code>
/// Application.Run(Desktop.Default, () => new Window("Hello") { Content = "Hello" });
/// </code>
/// </remarks>
public static class Desktop
{
    /// <summary>Creates a window system whose frames are drawn by the GPU, with Vulkan. Each use of the property creates another one.</summary>
    /// <remarks>Without a driver for Vulkan 1.3, <c>Application.Run</c> throws a <see cref="PlatformNotSupportedException"/>.</remarks>
    public static IWindowPlatform Vulkan => new SdlPlatform(new VulkanSurfaces(acceptsCpu: true));

    /// <summary>Creates a window system whose frames are drawn by the GPU of a Mac, with Metal. Each use of the property creates another one.</summary>
    /// <remarks>It needs a Mac with Apple silicon and macOS 26 or later, and no driver for Vulkan. <see cref="Default"/> takes it there by itself.</remarks>
    /// <exception cref="PlatformNotSupportedException">This is another computer.</exception>
    public static IWindowPlatform Metal
        => MetalGraphics.IsSupported ? new SdlPlatform(new MetalSurfaces()) : throw new PlatformNotSupportedException("Desktop.Metal needs a Mac with Apple silicon and macOS 26. Desktop.Default runs on each computer.");

    /// <summary>
    /// Creates a window system whose frames are drawn by the GPU when there is one with Metal or with a driver for Vulkan 1.3, and by the CPU otherwise. Each use of the property creates another one.
    /// </summary>
    /// <remarks>
    /// On a Mac with Apple silicon and macOS 26 or later the GPU draws with Metal, and on each other computer with Vulkan. The CPU also goes on when the driver fails later, and
    /// <see cref="Application.Graphics"/> tells which of them draws, and why. A driver that draws with the CPU itself does not count as a GPU. The program contains each renderer that its
    /// system can use.
    /// </remarks>
    public static IWindowPlatform Default
        // IsSupported asks for the processor too. But the compiler of native programs leaves all of Metal out for a Mac of Intel only when this is asked here.
        => new SdlPlatform(new DefaultSurfaces(RuntimeInformation.ProcessArchitecture == Architecture.Arm64 && MetalGraphics.IsSupported ? new MetalSurfaces() : new VulkanSurfaces(acceptsCpu: false)));

    /// <summary>
    /// Creates a window system whose frames are drawn by the CPU, for a computer without a GPU. Each use of the property creates another one.
    /// </summary>
    public static IWindowPlatform Software => new SdlPlatform(new SoftwareSurfaces());

    /// <summary>Shows what the application writes with <see cref="Console"/> in the terminal from which somebody has started it, also when it is a <c>WinExe</c> on Windows.</summary>
    /// <remarks>
    /// <para>
    /// A <c>WinExe</c> gives the terminal back at once, but has no console: the help, a wrong option, an error and the lines of a trace would be lost. After this call they are in the
    /// terminal, below the next prompt. An unhandled exception is there too. Output that goes to a file or to another program stays as it is.
    /// </para>
    /// <para>
    /// The application goes on when somebody closes the terminal or presses Ctrl+C there. Only while it writes does it belong to the terminal, so an application that writes all the time can
    /// end with it. On macOS and Linux this does nothing.
    /// </para>
    /// <para>Call it first: it replaces a writer that <see cref="Console.SetOut"/> or <see cref="Console.SetError"/> has set before. A second call does nothing.</para>
    /// <code>
    /// Desktop.UseParentConsole();
    /// Application.Run(Desktop.Default, () => new Window("Hello") { Content = "Hello" });
    /// </code>
    /// </remarks>
    public static void UseParentConsole()
    {
        if (OperatingSystem.IsWindows())
        {
            ParentConsole.Use();
        }
    }

    /// <summary>Lets the application run only once for each user. A second start gives its files to the first one, whose <see cref="Application.Opened"/> gets them, and ends.</summary>
    /// <param name="platform">The window system, before the application runs with it.</param>
    /// <returns>The same window system.</returns>
    /// <remarks>
    /// <para>The application needs an <see cref="ApplicationInfo.AppId"/>. The arguments of the first start come to <see cref="Application.Opened"/> too, so it is one place for all files.</para>
    /// <para>When the first process does not answer for three seconds, the second one runs too.</para>
    /// <code>
    /// Application.Run(Desktop.Default.WithSingleProcess(), new ApplicationInfo { AppId = "com.example.notes" }, () =>
    /// {
    ///     var notes = new NotesView();
    ///     Application.Current.Opened += request => notes.Open(request.Files);
    ///     return new Window("Notes") { Content = notes };
    /// });
    /// </code>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="platform"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">The window system is another one.</exception>
    public static IWindowPlatform WithSingleProcess(this IWindowPlatform platform)
    {
        ArgumentNullException.ThrowIfNull(platform);
        if (platform is not SdlPlatform sdl)
        {
            throw new NotSupportedException($"{platform.GetType().Name} is no window system of Desktop.");
        }

        sdl.UseSingleProcess(new SingleProcess());
        return platform;
    }
}
