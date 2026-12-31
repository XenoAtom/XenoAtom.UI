// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Windows in an area that close while code of the app fails or opens new ones, and who has the keyboard after it.</summary>
[TestClass]
public sealed class WindowCloseTests
{
    private readonly WindowArea _area = new();

    [TestMethod]
    public void ShowAsync_EndsAlsoWhenAnotherHandlerFails()
    {
        using var app = Start();
        var window = new Window("A");
        window.Closed += static (_, _) => throw new InvalidOperationException("Closed.");
        Task? shown = null;
        app.Run(() => shown = app.Application.ShowAsync(window));
        app.Run(() => Assert.ThrowsExactly<InvalidOperationException>(window.Close));
        Assert.IsTrue(shown!.IsCompletedSuccessfully);
    }

    [TestMethod]
    public void AnErrorOfTheNextWindow_LeavesNothingOfTheClosedOne()
    {
        using var app = Start();
        var (a, b) = (new Window("A"), new Window("B"));
        Show(app, a, b);
        a.StateChanged += Fail;
        app.Run(() => Assert.ThrowsExactly<InvalidOperationException>(b.Close));
        a.StateChanged -= Fail;
        Assert.IsFalse(b.IsOpen);
        CollectionAssert.AreEqual(new[] { a }, _area.Windows.ToArray());
        CollectionAssert.AreEqual(new[] { app.Window, a }, app.Application.OpenWindows.ToArray());
        app.Run(() => _area.Show(b));
        Assert.IsTrue(b.IsActive, "It can open again.");

        static void Fail(object? sender, EventArgs e) => throw new InvalidOperationException("Active.");
    }

    [TestMethod]
    public void WhatALeavingWindowOpens_ClosesWithIt()
    {
        using var app = Start();
        var a = new Window("A");
        var late = new Window("Late") { Owner = a };
        a.Content = new Hook { Detached = () => app.Application.Show(late) };
        Show(app, a);
        app.Run(a.Close);
        Assert.IsFalse(late.IsOpen);
        Assert.HasCount(1, app.Application.OpenWindows);
    }

    [TestMethod]
    public void AWindowThatClosesWhileItsAreaLeaves_IsGone()
    {
        using var app = Start();
        var a = new Window("A");
        a.Content = new Hook { Detached = a.Close };
        Show(app, a);
        app.Run(() => app.Window.Content = null);
        Assert.IsFalse(a.IsOpen);
        Assert.IsNull(a.Application);
        Assert.IsEmpty(_area.Windows);
        CollectionAssert.AreEqual(new[] { app.Window }, app.Application.OpenWindows.ToArray());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AWindowThatFailsToOpen_TakesItsOwnWithIt(bool isDetached)
    {
        using var app = Start();
        var a = new Window("A");
        var tool = new Window("Tool") { Owner = a };
        a.Content = new Hook
        {
            Attached = () =>
            {
                app.Application.Show(tool);
                throw new InvalidOperationException("Attached.");
            },
        };
        if (isDetached)
        {
            app.Run(() => app.Window.Content = null);
            app.Run(() => _area.Show(a));
            Assert.ThrowsExactly<InvalidOperationException>(() => app.Run(() => app.Window.Content = _area));
            app.Run(a.Close);
        }
        else
        {
            app.Run(() => Assert.ThrowsExactly<InvalidOperationException>(() => _area.Show(a)));
        }

        Assert.IsFalse(a.IsOpen);
        Assert.IsFalse(tool.IsOpen);
    }

    [TestMethod]
    public void CloseAll_AsksAWindowThatCameMeanwhile()
    {
        using var app = Start();
        var inside = new WindowArea();
        var a = new Window("A") { Content = inside };
        var late = new Window("Late");
        var asked = 0;
        late.Closing += e =>
        {
            asked++;
            e.IsCanceled = true;
            return default;
        };
        a.Closing += _ =>
        {
            if (!late.IsOpen)
            {
                inside.Show(late);
            }

            return default;
        };
        Show(app, a);
        Task<bool>? done = null;
        app.Run(() => done = _area.CloseAllAsync());
        Assert.IsTrue(done!.IsCompletedSuccessfully);
        Assert.IsFalse(done.Result);
        Assert.AreEqual(1, asked);
        Assert.IsTrue(a.IsOpen);
        Assert.IsTrue(late.IsOpen);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void CloseAll_FromAWindowThatOpens_ComesToAnEnd()
    {
        using var app = Start();
        var a = new Window("A");
        a.Content = new Hook { Attached = () => _ = _area.CloseAllAsync() };
        Show(app, a);
        Assert.IsFalse(a.IsOpen, "It closes as soon as it has opened.");
        Assert.IsEmpty(_area.Windows);
    }

    [TestMethod]
    public void AQuestionThatAlwaysOpensAnother_ComesToAnEnd()
    {
        using var app = Start();
        var a = new Window("A");
        var count = 0;
        Show(app, a);
        app.Run(Open);
        try
        {
            app.Run(a.RequestClose);
        }
        catch (InvalidOperationException)
        {
            // The app hears of it.
        }

        Assert.IsLessThan(40, count);

        void Open()
        {
            var next = new Window("Next") { Owner = a };
            next.Closing += _ =>
            {
                if (++count < 40)
                {
                    Open();
                }

                return default;
            };
            _area.Show(next);
        }
    }

    [TestMethod]
    public void AWindowThatAlwaysComesBack_DoesNotStopTheEnd_InAnAreaWithoutWindow()
    {
        var a = new Window("A");
        var count = 0;
        _area.Show(a);
        Open();
        Assert.ThrowsExactly<InvalidOperationException>(a.Close);
        Assert.IsLessThan(40, count);
        Assert.IsFalse(a.IsOpen);
        Assert.IsEmpty(_area.Windows);

        void Open()
        {
            var next = new Window("Next") { Owner = a };
            next.Closed += (_, _) =>
            {
                if (++count < 40)
                {
                    Open();
                }
            };
            _area.Show(next);
        }
    }

    [TestMethod]
    public void TheOwner_HearsNothingWhileItCloses()
    {
        using var app = Start();
        var a = new Window("A");
        var tool = new Window("Tool") { Owner = a };
        Show(app, a, tool);
        Assert.IsTrue(tool.IsActive);
        var count = 0;
        a.StateChanged += (_, _) => count++;
        app.Run(a.Close);
        Assert.AreEqual(0, count);
    }

    [TestMethod]
    public void TheWindowAround_IsActiveAgain_WithoutAnyControl()
    {
        using var app = Start();
        var inside = new WindowArea();
        var a = new Window("A") { Content = inside };
        var b = new Window("B");
        app.Run(() =>
        {
            _area.Show(a);
            inside.Show(b);
        });
        app.Run(b.Close);
        Assert.IsTrue(a.IsActive);
        app.PressKey(Key.F4, KeyModifiers.Control);
        Assert.IsFalse(a.IsOpen);
        Assert.IsNull(app.Window.Inner!.Active);
    }

    [TestMethod]
    public void AWindowThatOpensAgain_GivesTheKeyboardToNobody()
    {
        using var app = Start();
        var field = new TextBox();
        var a = new Window("A") { Content = field };
        Show(app, a);
        app.Run(() => field.Focus());
        app.Run(a.Close);
        Show(app, a);
        Assert.IsFalse(field.IsFocused);
        Assert.IsTrue(a.IsActive);
    }

    [TestMethod]
    public void ADialogThatCloses_LeavesTheKeyboardWhereItIs()
    {
        using var app = Start();
        var field = new TextBox();
        var (a, b) = (new Window("A") { Content = field }, new Window("B"));
        var layer = new Layer { IsModal = true, Content = new Button("Yes") };
        Show(app, a);
        app.Run(() =>
        {
            field.Focus();
            layer.Open(field);
        });
        Show(app, b);
        app.Run(layer.Close);
        Assert.IsTrue(b.IsActive);
        Assert.IsFalse(field.IsFocused);
    }

    [TestMethod]
    public void AFieldThatHadTheKeyboard_IsNotKept()
    {
        using var app = Start();
        var field = RemoveField();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.IsFalse(field.IsAlive);
        GC.KeepAlive(app);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        WeakReference RemoveField()
        {
            var box = new TextBox();
            app.Run(() => _area.Content = box);
            app.Run(() => box.Focus());
            Show(app, new Window("A"));
            app.Run(() => _area.Content = null);
            app.Turn();
            return new WeakReference(box);
        }
    }

    private TestApplication Start()
    {
        var app = new TestApplication(() => new Window("Main") { TitleBar = null, Content = _area, Width = 600, Height = 400 });
        app.Activate();
        return app;
    }

    private void Show(TestApplication app, params Window[] windows) => app.Run(() => Array.ForEach(windows, _area.Show));

    private sealed class Hook : Visual
    {
        public Action? Attached { get; init; }

        public Action? Detached { get; init; }

        protected override void OnAttached() => Attached?.Invoke();

        protected override void OnDetached() => Detached?.Invoke();
    }
}
