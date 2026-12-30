// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What runs after the last window has closed, before the application ends.</summary>
[TestClass]
public sealed class LastTurnTests
{
    private readonly TextBlock _status = new("Asked");
    private readonly List<string> _log = [];
    private readonly int _thread = Environment.CurrentManagedThreadId;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnswerOfADialog_ComesOnTheUIThread(bool isOwnWindow)
    {
        using var app = Show();
        app.Run(Ask);
        app.Run(app.Application.Shutdown);
        Assert.IsFalse(app.IsRunning);
        Assert.AreEqual("Cancel, inner, outer", string.Join(", ", _log));
        Assert.AreEqual("Cancel", _status.Text, "The next line of most handlers changes a control.");

        // An error in it would end the program, because nobody waits for it.
        async void Ask()
        {
            await AskInner();
            Log("outer");
        }

        async Task AskInner()
        {
            var answer = isOwnWindow ? await new Dialog("Save?", null, DialogButton.OK, DialogButton.Cancel).ShowAsync() : await Dialog.AskAsync(app.Window, "Save?", DialogButton.OK, DialogButton.Cancel);
            Log(answer.Text);
            _status.Text = answer.Text;
            await Task.Yield();
            Log("inner");
        }
    }

    [TestMethod]
    public void AnswerOfADialog_ComesOnARealUIThread()
    {
        Window window = null!;
        var (before, after) = (0, 0);
        using (var run = new ThreadedRun(() => window = new Window("Test") { Content = _status }))
        {
            run.Run(() =>
            {
                before = Environment.CurrentManagedThreadId;
                Ask();
            });

            // The system ends the application now.
        }

        Assert.AreNotEqual(0, before);
        Assert.AreEqual(before, after);

        async void Ask()
        {
            await Dialog.AskAsync(window, "Save?");
            _status.Text = "Closed";
            after = Environment.CurrentManagedThreadId;
        }
    }

    [TestMethod]
    public void Error_IsOneOfTheApplication()
    {
        using var app = Show();
        app.Application.Failed += e => Log(e.Message);
        app.Run(Ask);
        app.Run(app.Window.Close);
        Assert.AreEqual("Wrong", string.Join(", ", _log));

        async void Ask()
        {
            await Dialog.AskAsync(app.Window, "Save?");
            throw new InvalidOperationException("Wrong");
        }
    }

    [TestMethod]
    public void WorkWithoutAnEnd_EndsWithTheApplication()
    {
        var isOver = false;
        using var app = Show();
        app.Run(() =>
        {
            app.Window.Close();
            Repeat();
        });
        Assert.IsFalse(app.IsRunning);
        Assert.IsTrue(_log.Count is > 1 and < 100, $"{_log.Count}");
        isOver = true;

        void Repeat()
        {
            if (isOver)
            {
                return;
            }

            Log("again");
            SynchronizationContext.Current!.Post(_ => Repeat(), null);
        }
    }

    [TestMethod]
    public void NewWindow_DoesNotKeepTheApplication()
    {
        using var app = Show();
        app.Run(Ask);
        app.Run(app.Window.Close);
        Assert.IsFalse(app.IsRunning);
        Assert.AreEqual("shown", string.Join(", ", _log));

        async void Ask()
        {
            await Dialog.AskAsync(app.Window, "Save?");
            app.Application.Show(new Window("Late"));
            Log("shown");
        }
    }

    private void Log(string text)
    {
        Assert.AreEqual(_thread, Environment.CurrentManagedThreadId, text);
        _log.Add(text);
    }

    private TestApplication Show() => new(() => new Window("Test") { Width = 400, Height = 220, Content = new VStack(_status) });
}
