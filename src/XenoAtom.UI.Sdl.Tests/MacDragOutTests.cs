// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>
/// The drag of the system on macOS, as far as a process without a person can check it: AppKit calls the class of the source as it does in a drag, and the items have what the Finder takes.
/// The drag itself needs a person with a mouse.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class MacDragOutTests
{
    [TestMethod]
    [DataRow(DropEffect.Copy, 1u | 4u)]
    [DataRow(DropEffect.Move, 16u)]
    [DataRow(DropEffect.Copy | DropEffect.Move | DropEffect.Link, 1u | 2u | 4u | 16u)]
    public void TheSource_AllowsWhatTheAppAllows(DropEffect allowed, uint expected)
    {
        RequireMacOS();
        MacDragOut.Expect(new Sink(), allowed);
        try
        {
            Assert.AreEqual((nuint)expected, MacDragOut.AskOperations(isWithinApplication: false));

            // SDL takes back only a copy.
            Assert.AreEqual((nuint)(expected | 1 | 4), MacDragOut.AskOperations(isWithinApplication: true));
        }
        finally
        {
            MacDragOut.TellEnded(0);
        }
    }

    [TestMethod]
    [DataRow(16u, DropEffect.Copy | DropEffect.Move, "Move")]
    [DataRow(32u, DropEffect.Copy | DropEffect.Move, "None")]
    [DataRow(1u, DropEffect.Copy | DropEffect.Move, "Copy")]
    [DataRow(0u, DropEffect.Copy | DropEffect.Move, "None")]
    [DataRow(16u, DropEffect.Copy, "None")]
    public void TheEnd_GoesToTheWindow(uint operation, DropEffect allowed, string expected)
    {
        RequireMacOS();
        var sink = new Sink();
        MacDragOut.Expect(sink, allowed);
        MacDragOut.TellEnded(operation);
        Assert.AreEqual(expected, string.Join(", ", sink.Ended));

        // Only the drag that runs hears of it.
        MacDragOut.TellEnded(operation);
        Assert.AreEqual(expected, string.Join(", ", sink.Ended));
    }

    [TestMethod]
    public void TheItems_AreTheFiles_OrTheTextWithoutThem()
    {
        RequireMacOS();
        var files = new FileList(["/tmp/a b.txt", "/tmp/c.txt"]);
        Assert.AreEqual("file:///tmp/a%20b.txt | file:///tmp/c.txt", string.Join(" | ", MacDragOut.DescribeItems(new DropContent { Files = files, Text = "two" })));
        Assert.AreEqual("two", string.Join(" | ", MacDragOut.DescribeItems(new DropContent { Text = "two" })));
        Assert.AreEqual("two", string.Join(" | ", MacDragOut.DescribeItems(new DropContent { Files = new FileList([new Token()]), Text = "two" })));
    }

    [TestMethod]
    public void TheEventOfTheMouse_IsMade()
    {
        RequireMacOS();
        MacDragOut.DescribeItems(new DropContent { Text = "loads AppKit" });
        Assert.AreEqual(6, MacDragOut.GetEventType(MacDragOut.CreateEvent(0)));
    }

    [TestMethod]
    public void WithoutAnEventOfTheMouse_NoDragBegins()
    {
        RequireMacOS();
        var sink = new Sink();
        Assert.IsFalse(MacDragOut.Start(0, new DropContent { Text = "two" }, sink));
        MacDragOut.TellEnded(1);
        Assert.AreEqual("", string.Join(", ", sink.Ended));
    }

    private static void RequireMacOS()
    {
        if (!OperatingSystem.IsMacOS())
        {
            Assert.Inconclusive("Only macOS has AppKit.");
        }
    }

    /// <summary>A file without a path.</summary>
    private sealed class Token() : FileGrant("token", null);

    private sealed class Sink : IWindowSink
    {
        public List<DropEffect> Ended { get; } = [];

        public void DragOutEnded(DropEffect effect) => Ended.Add(effect);

        public void Resized(in WindowMetrics metrics)
        {
        }

        public void StateChanged(WindowState state)
        {
        }

        public void FrameDue(in FrameTiming timing)
        {
        }

        public void FrameShown(long frameId, in FrameTiming timing)
        {
        }

        public void Input(in Input.InputEvent input)
        {
        }

        public void TextInput(in Input.TextInputEvent input)
        {
        }

        public void CloseRequested(CloseReason reason)
        {
        }

        public void Exposed()
        {
        }

        public void DrawNow()
        {
        }
    }
}
