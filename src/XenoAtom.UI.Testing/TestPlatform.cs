// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Mcp.Offline;

namespace XenoAtom.UI.Testing;

/// <summary>The window system of a test.</summary>
internal sealed class TestPlatform(TestOptions options, TestClock clock) : PlayedPlatform(
    new PlayedOptions
    {
        Scale = options.Scale,
        Features = options.Features,
        SystemSettings = options.SystemSettings,
        ScreenReaders = options.ScreenReaders,
        Presenting = options.Presenting,
        CreatePresenter = options.CreatePresenter,
        HasOwnThread = options.Threads != TestThreads.One,
    }, clock);
