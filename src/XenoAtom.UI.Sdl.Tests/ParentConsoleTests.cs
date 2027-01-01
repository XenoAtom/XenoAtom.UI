// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>The output of a program that somebody reads stays where it is. A <c>WinExe</c> without a console needs a person on Windows, see plan 15.</summary>
[TestClass]
[DoNotParallelize] // The console is one for the process
public sealed class ParentConsoleTests
{
    [TestMethod]
    public void OutputThatSomebodyReads_StaysAsItIs()
    {
        // The test has a terminal, or is read by the program that runs it
        var (output, error) = (Console.Out, Console.Error);

        Desktop.UseParentConsole();

        Assert.AreSame(output, Console.Out);
        Assert.AreSame(error, Console.Error);
    }
}
