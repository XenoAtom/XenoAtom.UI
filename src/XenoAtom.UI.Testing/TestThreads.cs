// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Testing;

/// <summary>On which threads a <see cref="TestApplication"/> runs. What a test does and sees is the same.</summary>
public enum TestThreads
{
    /// <summary>All on the thread of the test: the application, and then its frame. A test that fails once fails each time.</summary>
    One,

    /// <summary>
    /// As a real application: the test is the UI thread, and the window system, scrolling, motion and frames have a thread of their own. This finds code
    /// that touches something from the wrong thread, such as a visual in a frame.
    /// </summary>
    Two,
}
