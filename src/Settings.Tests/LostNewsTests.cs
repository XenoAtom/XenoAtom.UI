// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;
using Settings.Shell;
using Settings.Sources;
using Settings.Views;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace Settings.Tests;

/// <summary>Files of which the system tells nothing: the app finds each change by itself, and only while somebody can see it.</summary>
[TestClass]
public sealed class LostNewsTests
{
    private readonly string _folder = Directory.CreateTempSubdirectory("settings-tests-").FullName;
    private int _lookCount;

    private string FilePath => Path.Combine(_folder, "look.json");

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void ChangeThatNobodyTells_IsSeen()
    {
        using var app = Open(out var view);
        Write("Marcato");
        PassUntil(app, () => GetTheme(view) == "\"Marcato\"");
        File.Delete(FilePath);
        PassUntil(app, () => GetTheme(view) == "\"System\"");

        // Another folder with the same name is another one for the system, too.
        Directory.Delete(_folder, recursive: true);
        Directory.CreateDirectory(_folder);
        Write("Aubade");
        PassUntil(app, () => GetTheme(view) == "\"Aubade\"");
    }

    [TestMethod]
    [DataRow(WindowState.Hidden)]
    [DataRow(WindowState.Active | WindowState.Covered)]
    public void WhileNobodySeesIt_NothingRuns(WindowState state)
    {
        using var app = Open(out var view);
        app.ChangeState(state);

        // One step can still be on its way. It reads the file on another thread, perhaps only after the write below, so what the view has then says nothing.
        app.Advance(TimeSpan.FromSeconds(5));
        var count = Volatile.Read(ref _lookCount);
        Write("Marcato");
        var work = app.CountWork(() => app.Advance(TimeSpan.FromHours(1)));
        Assert.AreEqual(0, work.Frames);
        Assert.AreEqual(count, Volatile.Read(ref _lookCount));

        // Who comes back sees what counts, and does not wait for the next step.
        app.ChangeState(WindowState.Active);
        app.WaitUntil(() => GetTheme(view) == "\"Marcato\"");
    }

    [TestMethod]
    public void WhileNothingChanges_NothingIsDrawn()
    {
        using var app = Open(out _);
        var count = Volatile.Read(ref _lookCount);
        var work = app.CountWork(() => app.Advance(TimeSpan.FromMinutes(1)));
        Assert.AreEqual(0, work.Frames);
        Assert.IsGreaterThan(count, Volatile.Read(ref _lookCount));
    }

    private static string GetTheme(SettingsView view) => view.Session.Groups[0].State!.Values.First(static value => value.Path == "theme").Value;

    /// <summary>Lets time pass until something is true. The files are read on other threads. The limit only ends a test that fails.</summary>
    private static void PassUntil(TestApplication app, Func<bool> condition)
    {
        var end = Environment.TickCount64 + 60_000;
        while (!condition())
        {
            Assert.IsLessThan(end, Environment.TickCount64, "The change was not seen.");
            app.Advance(TimeSpan.FromSeconds(1));
            Thread.Sleep(1);
        }
    }

    private TestApplication Open(out SettingsView view)
    {
        SettingsView settings = null!;
        var app = new TestApplication(() =>
        {
            var files = new FileSettings(new SettingsFile(Schemas.Read("look"), FilePath)) { Listen = static (_, _) => new MemoryStream() };
            return SettingsWindow.Create(new Counted(this, new SeveralSettings(files)), new SettingsLook(), null, out settings);
        });
        app.Activate();
        app.WaitUntil(() => settings.Session.Groups is [{ IsReady: true }]);
        app.FinishMotion();
        view = settings;
        return app;
    }

    private void Write(string theme) => File.WriteAllText(FilePath, $$"""{"theme":"{{theme}}"}""");

    /// <summary>Counts how often the app looks.</summary>
    private sealed class Counted(LostNewsTests test, ISettingsSource source) : ISettingsSource
    {
        public Task<IReadOnlyList<SettingsGroup>> ListAsync(CancellationToken cancellationToken = default) => source.ListAsync(cancellationToken);

        public Task<string> DescribeAsync(string group, CancellationToken cancellationToken = default) => source.DescribeAsync(group, cancellationToken);

        public IAsyncEnumerable<SettingsState> WatchAsync(string group, CancellationToken cancellationToken = default) => source.WatchAsync(group, cancellationToken);

        public void Refresh()
        {
            Interlocked.Increment(ref test._lookCount);
            source.Refresh();
        }

        public IAsyncEnumerable<SaveStep> SaveAsync(SaveRequest request, CancellationToken cancellationToken = default) => source.SaveAsync(request, cancellationToken);

        public Task ConfirmAsync(string id, CancellationToken cancellationToken = default) => source.ConfirmAsync(id, cancellationToken);
    }
}
