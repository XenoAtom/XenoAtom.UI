// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

#pragma warning disable CA1416 // These parts of the drag for Windows call nothing of Windows.

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>What the drag of the system on Windows decides itself, without Windows.</summary>
[TestClass]
public sealed class WindowsDragOutTests
{
    private const int Go = 0;
    private const int Drop = 0x00040100;
    private const int Cancel = 0x00040101;
    private const uint Left = 1;
    private const uint Right = 2;

    [TestMethod]
    [DataRow(1u, 1u, 1u, DropEffect.Copy)]
    [DataRow(1u, 1u, 0u, DropEffect.Copy)]
    [DataRow(2u, 2u, 0u, DropEffect.Move)]
    [DataRow(4u, 4u, 4u, DropEffect.Link)]
    [DataRow(0u, 0u, 0u, DropEffect.None)]

    // The Explorer has moved the files itself.
    [DataRow(0u, 0u, 2u, DropEffect.Move)]
    [DataRow(1u, 0u, 2u, DropEffect.Move)]
    [DataRow(0u, 2u, 0u, DropEffect.Move)]

    // What it was for the user counts, else the source deletes files that were only copied.
    [DataRow(2u, 1u, 1u, DropEffect.Copy)]
    [DataRow(0u, 2u, 1u, DropEffect.Copy)]
    public void TheEffect_IsWhatItWasForTheUser(uint effect, uint performed, uint logical, DropEffect expected) => Assert.AreEqual(expected, WindowsDragOut.ToEffect(effect, performed, logical));

    [TestMethod]
    [Timeout(8_000, CooperativeCancellation = false)]
    public void TheSource_SaysWhenTheDragEnds()
    {
        var answers = new List<int>();
        KeyModifiers? modifiers = null;
        PlayedPlatform.Run(static () => new Window("Test") { Content = new Button("Target").Drop(static (DropEvent _, string _) => { }) }, Play);
        CollectionAssert.AreEqual(new[] { Go, Go, Drop, Cancel, Cancel }, answers);
        Assert.AreEqual(KeyModifiers.Control | KeyModifiers.Shift, modifiers);

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            var isDone = false;
            platform.Platform.DragLater(drag =>
            {
                const uint shift = 4;
                const uint control = 8;
                var source = new WindowsDragOut.DropSource(drag);
                answers.Add(source.QueryContinueDrag(0, Left));
                answers.Add(source.QueryContinueDrag(0, Left | shift | control));
                modifiers = platform.Platform.Drops!.ReadModifiers!();
                answers.Add(source.QueryContinueDrag(0, 0));
                answers.Add(source.QueryContinueDrag(1, Left));
                answers.Add(source.QueryContinueDrag(0, Left | Right));
                isDone = true;
            });
            yield return () => isDone;
        }
    }

    /// <summary>The last window closes in a turn of the timer, while the pointer rests. Letting go then drops nothing.</summary>
    [TestMethod]
    [Timeout(8_000, CooperativeCancellation = false)]
    public void WhenTheApplicationEnds_TheDragIsCanceled()
    {
        var answer = Go;
        PlayedPlatform.Run(static () => new Window("Test") { Content = new Button("Target") }, Play);
        Assert.AreEqual(Cancel, answer);

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            platform.Platform.DragLater(drag =>
            {
                var source = new WindowsDragOut.DropSource(drag);
                while (drag.CanGoOn)
                {
                    drag.Turn();
                    Thread.Sleep(1);
                }

                answer = source.QueryContinueDrag(0, 0);
            });

            // The user closes the window now, and the application ends in the drag.
            yield break;
        }
    }
}
