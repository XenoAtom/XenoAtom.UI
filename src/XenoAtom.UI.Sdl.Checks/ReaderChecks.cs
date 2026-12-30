// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.AccessKit;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>What a screen reader gets from a real window, through the system.</summary>
internal static class ReaderChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("reader", ReadsAWindow), ("reader-popup", ReadsAPopup), ("reader-windows", EndsWithEachWindow)];

    private static void ReadsAWindow(CheckOptions options)
    {
        var presses = 0;
        var isOn = new State<bool>(false);
        var name = new State<string>("Save");
        var host = new TextBox { Name = "Host", Text = "one two" };
        CheckRun.Start(options with { HasScreenReaders = true }, () => Create(new VStack(
            new Button("Save").Name(() => name.Value).Click(() => presses++),
            new CheckBox("Keep a log").IsOn(isOn),
            host,
            new Button("Off") { IsEnabled = false },
            new TextBlock("A line of text"))), async (run, window) =>
        {
            await using var reader = RealReader.Create(run);
            await reader.SetListening(true);
            var elements = await ReadAll(reader, window, "Save");
            foreach (var element in elements)
            {
                Console.WriteLine($"         {element}");
            }

            CheckRun.IsTrue(elements.Any(static element => element.Value == "A line of text" || element.Name == "A line of text"));
            CheckRun.IsTrue(!elements.Single(static element => element.Name == "Off").IsEnabled);

            // A button, and what it is called after that.
            await reader.Press(window, "Save");
            await run.Until(() => presses == 1);
            name.Value = "Saved";
            await ReadAll(reader, window, "Saved");
            await reader.Press(window, "Keep a log");
            await run.Until(() => isOn.Value);

            // The places on the display: each one is below the one before, with the size that it has in the window.
            var button = elements.Single(static element => element.Name == "Save").Bounds;
            var box = elements.Single(static element => element.Name == "Keep a log").Bounds;
            CheckRun.IsTrue(button is { Width: > 0, Height: > 0 } && Math.Abs(button.Top - box.Top) > button.Height / 2);

            // Nothing runs while nothing changes, also with a reader.
            await run.Settle();
            var activity = run.Platform.Activity;
            await Task.Delay(200);
            CheckRun.AreEqual(activity, run.Platform.Activity);

            // A field: the keyboard, the text and the selection, both ways.
            await Activate(run, window);
            host.Focus();
            await Until(async () => await reader.GetFocus(window) == "Host");
            await reader.Select(window, "Host", 4, 3);
            await Until(async () => await reader.GetSelection(window, "Host") == (4, 3));
            await reader.SetValue(window, "Host", "three");
            await run.Until(() => host.Text == "three");
            await Until(async () => (await reader.Read(window)).Single(static element => element.Name == "Host").Value == "three");

            if (reader.CanLeave)
            {
                var semantics = AppInspector.Get(window.Application!).Semantics;
                await reader.GetEvents();
                window.Announce("Everything is saved");
                var events = new List<string>();
                await Until(async () =>
                {
                    events.AddRange(await reader.GetEvents());
                    return events.Exists(static text => text.Contains("object:announcement", StringComparison.Ordinal) && text.Contains("Everything is saved", StringComparison.Ordinal));
                });

                // The app makes no tree any more, and a new one when the reader comes back.
                await reader.SetListening(false);
                await run.Until(() => semantics.RunCount == 0);
                await reader.SetListening(true);
                await ReadAll(reader, window, "Saved");
            }
        });
    }

    private static void ReadsAPopup(CheckOptions options)
    {
        var presses = 0;
        var owner = new Button("Menu");
        var menu = new Menu(new MenuItem("Copy", () => presses++), new MenuItem("Paste", static () => { }));
        owner.Click(() => menu.Open(owner));
        CheckRun.Start(options with { HasScreenReaders = true }, () => Create(new VStack(owner)), async (run, window) =>
        {
            await using var reader = RealReader.Create(run);
            await reader.SetListening(true);
            await ReadAll(reader, window, "Menu");
            await reader.Press(window, "Menu");
            await ReadAll(reader, window, "Copy");
            await reader.Press(window, "Copy");
            await run.Until(() => presses == 1);
            await Until(async () => (await reader.Read(window)).All(static element => element.Name != "Copy"));
        });
    }

    /// <summary>Opens and closes windows with a reader. Nothing of them stays.</summary>
    private static void EndsWithEachWindow(CheckOptions options)
    {
        var count = options.IsSoftware ? 100 : 25;
        CheckRun.Start(options with { HasScreenReaders = true }, () => Create(new Button("First")), async (run, window) =>
        {
            await using var reader = RealReader.Create(run);
            await reader.SetListening(true);
            var semantics = AppInspector.Get(window.Application!).Semantics;
            await ReadAll(reader, window, "First");
            await run.Settle();
            var (windows, runs) = (ReaderWindow.Count, semantics.RunCount);
            CheckRun.AreEqual(1, windows);
            var threads = 0;
            for (var i = 0; i < count; i++)
            {
                var other = Create(new Button($"Second {i}"), $"Window {i}");
                window.Application!.Show(other);
                await run.Until(() => run.Platform.GetFrames(other) > 0);

                // The last ones are closed before the reader has an answer.
                if (i < count / 2)
                {
                    await ReadAll(reader, other, $"Second {i}");
                }
                else
                {
                    await reader.Read(other);
                }

                other.Close();
                await run.Until(() => ReaderWindow.Count == windows);
                if (i == count / 2)
                {
                    threads = Process.GetCurrentProcess().Threads.Count;
                }
            }

            await run.Until(() => semantics.RunCount == runs);

            // The animations of AppKit for a new window keep a thread each behind a locked screen.
            CheckRun.IsTrue(!OperatingSystem.IsLinux() || Process.GetCurrentProcess().Threads.Count <= threads + 4, "Each window leaves a thread.");
            await ReadAll(reader, window, "First");
        });
    }

    /// <summary>Makes a window the active one. Behind a locked screen there is none, so the bridge hears it from here.</summary>
    private static async Task Activate(CheckRun run, Window window)
    {
        if (run.User.CanActivate)
        {
            window.Activate();
            await run.Until(() => window.IsActive);
            return;
        }

        await run.Platform.Do(() =>
        {
            ReaderWindow.First.SetActive(true);
            return true;
        });
    }

    private static Window Create(Visual content, string title = "Reader") => new(title) { Width = 320, Height = 240, Content = content };

    /// <summary>Reads a window until something is in it. The first question starts to make the tree.</summary>
    private static async Task<IReadOnlyList<ReaderElement>> ReadAll(RealReader reader, Window window, string name)
    {
        IReadOnlyList<ReaderElement> elements = [];
        await Until(async () => (elements = await reader.Read(window)).Any(element => element.Name == name), $"There is {name}");
        return elements;
    }

    private static async Task Until(Func<Task<bool>> condition, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(condition))] string text = "")
    {
        var start = Stopwatch.GetTimestamp();
        while (!await condition())
        {
            if (Stopwatch.GetElapsedTime(start) > TimeSpan.FromSeconds(10))
            {
                throw new CheckFailedException($"This does not become true: {text}");
            }

            await Task.Delay(20);
        }
    }
}
