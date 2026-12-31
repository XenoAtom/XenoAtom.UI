// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Editor.Shell;
using Editor.Sources;
using Editor.Views;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace Editor.Tests;

/// <summary>The window of the app with a disk.</summary>
internal sealed class EditorBench : IDisposable
{
    // The window draws its title, as on each desktop.
    private static readonly TestOptions s_desktop = new()
    {
        Features = new TestOptions().Features | PlatformFeatures.WindowParts,
        Start = new DateTimeOffset(2026, 7, 9, 16, 20, 0, TimeSpan.Zero),
    };

    /// <summary>Opens the window.</summary>
    /// <param name="size">How large it is.</param>
    /// <param name="theme">The look.</param>
    /// <param name="disk">The disk. By default it is the one with the small project.</param>
    /// <param name="folder">The folder that opens. By default it is the small project, and an empty text is none.</param>
    /// <param name="store">The folder of the app. By default it has none.</param>
    public EditorBench(SizeF64? size = null, Theme? theme = null, IDisk? disk = null, string? folder = null, EditorStore? store = null)
    {
        EditorWindow editor = null!;
        App = new TestApplication(() =>
        {
            var application = Application.Current;
            application.Use(theme ?? Theme.Nocturne);
            if (disk is null)
            {
                disk = PracticeDisk.CreateSample(application.TimeProvider, out var project);
                folder ??= project;
            }

            var window = EditorWindow.Create(disk, store, folder is { Length: > 0 } ? folder : null, out editor);
            if (size is { } room)
            {
                (window.Width, window.Height) = (room.Width, room.Height);
            }

            return window;
        }, s_desktop);
        (Disk, Editor) = (disk!, editor);
        App.Run(() => Session.Told += (text, _, _) => Told.Add(text));
        App.Activate();
        App.WaitUntil(() => Editor.IsReady);
        if (Session.Folder is not null)
        {
            App.WaitUntil(() => Session.Folder.IsLoaded && Session.Folder.Files.IsThere);
        }

        App.FinishMotion();
    }

    public TestApplication App { get; }

    public IDisk Disk { get; }

    public EditorWindow Editor { get; }

    public EditorSession Session => Editor.Session;

    public WorkFolder Folder => Session.Folder!;

    /// <summary>Gets what the user was told.</summary>
    public List<string> Told { get; } = [];

    /// <summary>Gets the text in which the keys work.</summary>
    public FileView View => Editor.Active!;

    /// <summary>Opens a file of the folder and waits until it is read.</summary>
    /// <param name="way">Its way.</param>
    public FileView Open(string way)
    {
        FileView view = null!;
        App.Run(() => view = Editor.Open(Folder.GetPath(way)));
        App.WaitUntil(() => !view.Text.Document.IsLoading);
        App.FinishMotion();
        return view;
    }

    /// <summary>Closes the active tab as the user does. Call it on the thread of the app.</summary>
    public void RequestClose() => _ = Editor.Dock.CloseAsync([Editor.Dock.ActiveDocument!]);

    /// <summary>Closes a text without a question.</summary>
    public void Close(OpenText text)
    {
        App.Run(() => Editor.Documents.Remove(Session.GetDocument(text)));
        App.Turn();
    }

    /// <summary>Gets the open texts in the order of the layout, one for each view. One with changes has a star.</summary>
    public string GetTabs() => Get(() => string.Join(' ', Editor.Documents.Keys.Select(Editor.Documents.Find).Select(static document => document!.Name + (document.Text is { IsChanged: true } ? "*" : ""))));

    /// <summary>Opens folders of the tree, one after the other.</summary>
    public void Expand(params ReadOnlySpan<string> ways)
    {
        foreach (var way in ways)
        {
            App.Run(() => Editor.Tree.Expanded.Add(way));
            App.WaitUntil(() => Folder.Find(way) is { Children.IsLoaded: true });
        }

        App.FinishMotion();
    }

    /// <summary>Looks for a text in all files and waits for the end.</summary>
    public void Find(string text)
    {
        App.Run(() => Editor.Context.Commands.FindInFiles.Execute());
        App.Run(() => Editor.Find.Ask(text, replaces: false));
        App.Advance(TimeSpan.FromMilliseconds(300));
        App.WaitUntil(() => Editor.Find.Search is { IsRunning: false });
        App.FinishMotion();
    }

    /// <summary>Asks something on the thread of the app.</summary>
    public T Get<T>(Func<T> read)
    {
        var value = default(T)!;
        App.Run(() => value = read());
        return value;
    }

    /// <summary>Gets the whole text of a file as it is in the app.</summary>
    public string GetText(OpenText text) => Get(() => text.Document.CurrentSnapshot.ToString());

    /// <summary>Runs something that waits for the disk, and gives back what it says.</summary>
    public T Wait<T>(Func<Task<T>> start)
    {
        Task<T> task = null!;
        App.Run(() => task = start());
        App.WaitUntil(() => task.IsCompleted);
        App.FinishMotion();
        return task.GetAwaiter().GetResult();
    }

    /// <summary>Runs something that waits for the disk.</summary>
    public void Wait(Func<Task> start) => Wait(async () =>
    {
        await start();
        return true;
    });

    public void Dispose() => App.Dispose();
}
