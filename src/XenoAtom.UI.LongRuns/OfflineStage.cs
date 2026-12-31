// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.LongRuns;

/// <summary>An app in the host of the tests: one thread, a clock that is moved, and no window of the system.</summary>
internal sealed class OfflineStage(TestApplication app) : IStage
{
    private readonly ITestDriver _driver = app;

    public Application Application => app.Application;

    public T Do<T>(Func<T> action)
    {
        T result = default!;
        app.Run(() => result = action());
        return result;
    }

    public void Send(Window window, InputEvent input)
    {
        if (window.Application is not null)
        {
            app.Send(app.Inspector.GetNode(window), input);
        }
    }

    public void Write(Window window, string text)
    {
        if (window.IsActive && app.TextInput is not null)
        {
            app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = text });
        }
    }

    public void Pass(TimeSpan time) => app.Advance(time);

    public void SetScale(Window window, double scale) => _driver.SetScale(app.Inspector.GetNode(window), scale);

    public void Resize(Window window, SizeF64 size) => _driver.Resize(app.Inspector.GetNode(window), size);

    public void ChangeState(Window window, WindowState state)
    {
        if (window.Application is not null)
        {
            _driver.ChangeState(app.Inspector.GetNode(window), state);
        }
    }

    public void ForgetLetters()
    {
        // Nothing is drawn here.
    }

    public void SetSystem(bool isDark, bool isHighContrast, double textScale, bool hasReducedMotion)
    {
        app.System.IsDark = isDark;
        app.System.IsHighContrast = isHighContrast;
        app.System.TextScale = textScale;
        app.System.HasReducedMotion = hasReducedMotion;
    }
}
