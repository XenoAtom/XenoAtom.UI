// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>
/// What the user drags out of the windows of the application, to another program. Only on Windows a program can play the user for the drag of the system: there it runs with Wine, and
/// <c>CHECK_MOUSE=1</c>. On macOS it needs a person.
/// </summary>
internal static class DragOutChecks
{
    /// <summary>The argument with which this program is the other one, which takes the drop.</summary>
    public const string AppArgument = "drag-out-target";

    private const int Top = 75, Left = 50, Beside = 600;

    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("drag-out-data", MakesTheData), ("drag-out", DragsToAnotherProgram), ("drag-out-back", static options => ComesBack(options, isCanceled: false)), ("drag-out-cancel", static options => ComesBack(options, isCanceled: true))];

    /// <summary>The other program: a window beside the first one that takes files and texts, and says what comes.</summary>
    public static void RunApp(bool isSoftware)
    {
        var said = new List<string>();
        var target = new ZStack { Width = 300, Height = 200 }
            .Drop((DropEvent _, FileList files) => Say($"files {string.Join('|', files.Select(static file => file.Name))}"))
            .Drop((DropEvent _, string text) => Say($"text {text}"));
        CheckRun.Start(new CheckOptions(AppArgument, isSoftware, null), () => new Window("Target") { Width = 300, Height = 200, Content = target }, async (run, window) =>
        {
            await Place(run, window, Beside);
            await run.ShowsItsScene(window);
            Say("shown");
            var drags = run.Platform.Get(window).Drags;
            if (await WaitFor(() => !drags.IsEmpty, 40))
            {
                Say("over");
            }

            await WaitFor(() => said.Exists(static line => line.StartsWith("files", StringComparison.Ordinal)), 20);
            window.Close();
        });

        void Say(string line)
        {
            said.Add(line);
            Console.WriteLine(line);
        }
    }

    private static void MakesTheData(CheckOptions options)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new CheckSkippedException("Only Windows has this data of a drag.");
        }

        var folder = Directory.CreateTempSubdirectory("xaui-drag-out-");
        try
        {
            var file = Path.Combine(folder.FullName, "a \u00E9.txt");
            File.WriteAllText(file, "");
            var data = WindowsDragOut.CreateData(new DropContent { Files = new FileList([file, Path.Combine(folder.FullName, "gone.txt")]), Text = "two" });
            CheckRun.IsTrue(data != 0, "The shell has made no data.");
            CheckRun.AreEqual(file, string.Join('|', WindowsDragOut.ReadFiles(data)));
            CheckRun.AreEqual(null, WindowsDragOut.ReadText(data));
            System.Runtime.InteropServices.Marshal.Release(data);

            data = WindowsDragOut.CreateData(new DropContent { Text = "only" });
            CheckRun.AreEqual("only", WindowsDragOut.ReadText(data));
            System.Runtime.InteropServices.Marshal.Release(data);
            CheckRun.AreEqual((nint)0, WindowsDragOut.CreateData(new DropContent()));
            CheckRun.AreEqual("", WindowsDragOut.CheckMedia());

            // What the Explorer says after a move on one disk, and after other ones.
            CheckRun.AreEqual(DropEffect.Move, WindowsDragOut.ToEffect(0, 0, 2));
            CheckRun.AreEqual(DropEffect.Move, WindowsDragOut.ToEffect(1, 0, 2));
            CheckRun.AreEqual(DropEffect.Move, WindowsDragOut.ToEffect(2, 2, 0));
            CheckRun.AreEqual(DropEffect.Copy, WindowsDragOut.ToEffect(1, 1, 1));
            CheckRun.AreEqual(DropEffect.None, WindowsDragOut.ToEffect(0, 0, 0));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static void DragsToAnotherProgram(CheckOptions options)
    {
        RequireWindows();
        var folder = Directory.CreateTempSubdirectory("xaui-drag-out-");
        var said = new List<string>();
        var heard = new List<string>();
        Process? other = null;
        try
        {
            var file = Path.Combine(folder.FullName, "a.txt");
            File.WriteAllText(file, "");
            var source = new Plate(new TextBlock("Source")) { Width = 300, Height = 200 }
                .Drag(() => new DragData(new FileList([file]), "a file") { Ended = effect => said.Add($"ended {effect}") });
            CheckRun.Start(options, () => new Window("Source") { Width = 300, Height = 200, Content = source }, async (run, window) =>
            {
                await Place(run, window, Left);
                await run.ShowsItsScene(window);
                other = StartOther(options, heard);
                CheckRun.IsTrue(await WaitFor(() => Has(heard, "shown"), 30), "The other program shows no window.");
                await run.Settle();

                // As a hand does: a program begins a drag only after a few moves.
                var from = RealUser.GetCenter(source);
                run.User.Move(window, from);
                run.User.Press(PointerButton.Left);
                const int steps = 16;
                var (fromX, fromY, toX, toY) = (Left + (int)from.X, Top + (int)from.Y, Beside + 150, Top + 100);
                for (var i = 1; i <= steps; i++)
                {
                    run.User.MoveOnScreen(fromX + ((toX - fromX) * i / steps), fromY + ((toY - fromY) * i / steps));
                    await Task.Delay(30);
                }

                // The drag of the system begins later than the moves, and a user lets go only over a target that has seen it.
                var isOver = false;
                for (var watch = Stopwatch.StartNew(); !isOver && watch.Elapsed.TotalSeconds < 20; isOver = Has(heard, "over"))
                {
                    run.User.MoveOnScreen(toX + (int)(watch.ElapsedMilliseconds / 50 % 8), toY);
                    await Task.Delay(50);
                }

                run.User.Release(PointerButton.Left);
                CheckRun.IsTrue(isOver, "The other program has not seen the drag.");
                await run.Until(() => said.Exists(static text => text.StartsWith("ended", StringComparison.Ordinal)));
                CheckRun.IsTrue(await WaitFor(() => Has(heard, "files a.txt"), 10), $"The other program has heard \"{string.Join(" / ", Heard(heard))}\", and the source \"{string.Join('|', said)}\".");
                CheckRun.AreEqual("ended Copy", string.Join('|', said));
                window.Close();
            });
        }
        finally
        {
            if (other is { HasExited: false })
            {
                other.Kill();
                other.WaitForExit();
            }

            other?.Dispose();
            folder.Delete(recursive: true);
        }
    }

    /// <summary>What has left the application comes back: a target there hears of it while the button is down, and gets the object of the application.</summary>
    /// <param name="options">How the check runs.</param>
    /// <param name="isCanceled">Whether the right button takes the drag back over the target. Then nothing drops.</param>
    private static void ComesBack(CheckOptions options, bool isCanceled)
    {
        RequireWindows();
        var said = new List<string>();
        var source = new Plate(new TextBlock("Source")) { Width = 150, Height = 200 }
            .Drag(() => new DragData(new Note("one"), "a text") { Allowed = DropEffect.Move, Ended = effect => said.Add($"ended {effect}") });
        var target = new ZStack { Width = 150, Height = 200 }
            .Drop((DropEvent e, Note? note) => said.Add($"over {note?.Name} {e.Effect}"), (DropEvent e, Note note) => said.Add($"drop {note.Name} {e.Effect}"));
        CheckRun.Start(options, () => new Window("Source") { Width = 300, Height = 200, Content = new HStack(source, target) }, async (run, window) =>
        {
            await Place(run, window, Left);
            await run.ShowsItsScene(window);
            var watched = run.Platform.Get(window);
            var from = RealUser.GetCenter(source);
            run.User.Move(window, from);
            run.User.Press(PointerButton.Left);
            var (x, y) = (Left + (int)from.X, Top + (int)from.Y);

            // Not over the target on the way out.
            for (var i = 1; i <= 12; i++)
            {
                run.User.MoveOnScreen(x, y + (i * 25));
                await Task.Delay(30);
            }

            CheckRun.IsTrue(await WaitFor(() => watched.HasDraggedOut, 20), "No drag of the system has begun.");
            CheckRun.AreEqual("", string.Join('|', said));

            // The system begins a little later, and the button stays down.
            var isBack = false;
            var frames = watched.Frames;
            for (var watch = Stopwatch.StartNew(); !isBack && watch.Elapsed.TotalSeconds < 20; isBack = said.Contains("over one Move"))
            {
                run.User.MoveOnScreen(Left + 220 + (int)(watch.ElapsedMilliseconds / 50 % 8), Top + 100);
                await Task.Delay(50);
            }

            CheckRun.IsTrue(isBack, $"The target has not seen the drag: \"{string.Join('|', said)}\".");
            await run.Until(() => watched.Frames > frames);
            CheckRun.IsTrue(!said.Exists(static text => text.StartsWith("ended", StringComparison.Ordinal)), "The drag has ended before the button went up.");
            if (isCanceled)
            {
                run.User.Press(PointerButton.Right);
                await run.Until(() => said.Exists(static text => text.StartsWith("ended", StringComparison.Ordinal)));
                run.User.Release(PointerButton.Right);
            }

            run.User.Release(PointerButton.Left);
            await run.Until(() => said.Exists(static text => text.StartsWith("ended", StringComparison.Ordinal)));
            await run.Settle();
            CheckRun.AreEqual(isCanceled ? "ended None" : "drop one Move|ended Move", string.Join('|', said.Where(static text => !text.StartsWith("over", StringComparison.Ordinal))));
            window.Close();
        });
    }

    private sealed record Note(string Name);

    /// <summary>Waits for another process, which can take longer than the patience of a check.</summary>
    private static async Task<bool> WaitFor(Func<bool> condition, int seconds)
    {
        for (var watch = Stopwatch.StartNew(); watch.Elapsed.TotalSeconds < seconds; await Task.Delay(50))
        {
            if (condition())
            {
                return true;
            }
        }

        return condition();
    }

    private static string[] Heard(List<string> heard)
    {
        lock (heard)
        {
            return [.. heard];
        }
    }

    private static bool Has(List<string> heard, string line)
    {
        lock (heard)
        {
            return heard.Contains(line);
        }
    }

    private static Process StartOther(CheckOptions options, List<string> heard)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!) { RedirectStandardOutput = true };
        foreach (var argument in (string[])[Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet" ? typeof(DragOutChecks).Assembly.Location : "", AppArgument, .. options.IsSoftware ? ["software"] : Array.Empty<string>()])
        {
            if (argument.Length > 0)
            {
                start.ArgumentList.Add(argument);
            }
        }

        var process = Process.Start(start)!;
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is { } line)
            {
                lock (heard)
                {
                    heard.Add(line.Trim());
                }
            }
        };
        process.BeginOutputReadLine();
        return process;
    }

    private static async Task Place(CheckRun run, Window window, int left)
    {
        var handle = run.Platform.Get(window).Inner.NativeWindow;
        await run.Platform.Do(() => (bool)SDL_SetWindowPosition(handle, left, Top));
        await run.Settle();
    }

    private static void RequireWindows()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new CheckSkippedException("Only on Windows a program can play the user for the drag of the system. On macOS it needs a person.");
        }
    }
}
