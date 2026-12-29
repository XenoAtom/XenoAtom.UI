// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Testing;

/// <summary>The application is not as a test expects. The message shows what is there instead.</summary>
/// <remarks>It is not an exception of a test framework, so it works with each of them.</remarks>
public sealed class TestFailedException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="TestFailedException"/> class.</summary>
    /// <param name="message">What is wrong, and what is there.</param>
    public TestFailedException(string message) : base(message)
    {
    }
}
