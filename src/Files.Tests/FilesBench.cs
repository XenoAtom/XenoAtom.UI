// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using Files.Shell;
using Files.Sources;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace Files.Tests;

/// <summary>The window of the app with a disk.</summary>
internal sealed class FilesBench : IDisposable
{
    // The window draws its title, as on each desktop.
    private static readonly TestOptions s_desktop = new() { Features = new TestOptions().Features | PlatformFeatures.WindowParts };

    public FilesBench(SizeF64? size = null, Theme? theme = null, Func<TimeProvider, IFileSource>? create = null)
    {
        FilesWindow files = null!;
        App = new TestApplication(() =>
        {
            Application.Current.Use(theme ?? Theme.Nocturne);
            Source = create?.Invoke(Application.Current.TimeProvider) ?? PracticeFiles.CreateSample(Application.Current.TimeProvider);
            var window = FilesWindow.Create(Source, out files);
            if (size is { } room)
            {
                (window.Width, window.Height) = (room.Width, room.Height);
            }

            return window;
        }, s_desktop);
        Files = files;
        App.Activate();
        WaitForFiles();
    }

    public TestApplication App { get; }

    public IFileSource Source { get; private set; } = null!;

    public PracticeFiles Disk => (PracticeFiles)Source;

    public FilesWindow Files { get; }

    public FilesSession Session => Files.Session;

    /// <summary>Gets the names in the list, in their order.</summary>
    public string[] Names => [.. Session.View.Items.Select(static entry => entry.Name)];

    /// <summary>Gets the row of a file that can be seen.</summary>
    public TestNode Row(string name) => App.FindAll(Role.Row).First(row => row.Name?.StartsWith($"{name},", StringComparison.Ordinal) == true);

    /// <summary>Waits until all that somebody looks at was read, and the list shows it.</summary>
    public void WaitForFiles()
    {
        App.WaitUntil(() => Session.Current is not null && !Session.View.IsReading && Session.Readers.Values.All(static reader => reader.Last is not null));
        App.FinishMotion();
    }

    /// <summary>Lets some time pass in steps, so that what waits for the clock and what waits for the disk take turns.</summary>
    public void Pass(double seconds)
    {
        for (var i = 0; i < seconds * 10; i++)
        {
            App.Advance(TimeSpan.FromMilliseconds(100));
        }
    }

    /// <summary>Lets time pass until something is so. The disk works on real threads.</summary>
    public void PassUntil(Func<bool> condition, string? what = null)
    {
        var begin = System.Diagnostics.Stopwatch.GetTimestamp();
        while (!condition())
        {
            Assert.IsLessThan(10, System.Diagnostics.Stopwatch.GetElapsedTime(begin).TotalSeconds, $"{what ?? "It never happens."}\n{App.GetTree()}");
            App.Advance(TimeSpan.FromMilliseconds(100));
            Thread.Sleep(1);
        }

        App.FinishMotion();
    }

    /// <summary>Gets the full path of <c>a/b</c> on the disk.</summary>
    public string Path(string path) => System.IO.Path.Join(Session.Places[0].Path, path.Replace('/', System.IO.Path.DirectorySeparatorChar));

    /// <summary>Takes back the last work, and waits for the end.</summary>
    public void Undo()
    {
        PassUntil(() => Files.Changes.UndoName is not null, "There is nothing to take back.");
        XenoAtom.UI.BackgroundTask task = null!;
        App.Run(() => task = Files.Changes.Undo()!);
        PassUntil(() => task.State is not BackgroundTaskState.Running);
        Pass(.1);
    }

    public void Open(string path)
    {
        var full = Path(path);
        App.Run(() => _ = Session.GoToAsync(full));
        PassUntil(() => Session.Current?.Path == full && !Session.View.IsReading, $"{path} does not open.");
    }

    public void Dispose() => App.Dispose();
}
