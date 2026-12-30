// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the user opens with an application that already runs.</summary>
[TestClass]
public sealed class OpenedTests
{
    [TestMethod]
    public void Files_ComeToTheApplication_AndTheWindowComesToTheFront()
    {
        using var app = new TestApplication(static () => new Window("Main"));
        var requests = new List<ActivationRequest>();
        app.Run(() => app.Application.Opened += requests.Add);
        app.Run(() => app.Window.State |= WindowState.Hidden);
        Assert.IsFalse(Read(app, () => app.Window.IsActive));

        app.System.Open("/tmp/a.txt", "/tmp/b.txt");
        CollectionAssert.AreEqual(new[] { "a.txt", "b.txt" }, requests.Single().Files.Select(static file => file.Name).ToArray());
        Assert.IsTrue(Read(app, () => app.Window.IsActive));
        Assert.AreEqual(WindowState.None, Read(app, () => app.Window.State & WindowState.Hidden));

        app.System.Open();
        Assert.AreEqual(2, requests.Count);
        Assert.AreEqual(0, requests[1].Files.Count);
        Assert.IsTrue(requests[1].Arguments.IsEmpty);
    }

    [TestMethod]
    public void TheWindow_IsTheOneThatWasActiveLast()
    {
        using var app = new TestApplication(static () => new Window("Main"));
        Window second = null!, third = null!;
        app.Run(() =>
        {
            app.Application.Show(second = new Window("Second"));
            app.Application.Show(third = new Window("Third"));
        });
        app.Run(second.Activate);
        app.Run(() => second.State |= WindowState.Hidden);
        app.System.Open();
        Assert.IsTrue(Read(app, () => second.IsActive));

        // It is not kept after its end.
        app.Run(second.Close);
        Assert.IsFalse(Read(app, () => ReferenceEquals(app.Application.LastActive, second)));
        app.System.Open();
    }

    [TestMethod]
    public void WhatComesEarly_WaitsForTheFirstWhoListens()
    {
        using var app = new TestApplication(static () => new Window("Main"));
        app.System.Open("/tmp/a.txt");
        app.System.Open("/tmp/b.txt");
        var names = new List<string>();
        Action<ActivationRequest> listen = request => names.Add(request.Files.Single().Name);
        app.Run(() => app.Application.Opened += listen);
        CollectionAssert.AreEqual(new[] { "a.txt", "b.txt" }, names);
        app.Run(() => app.Application.Opened += listen);
        Assert.AreEqual(2, names.Count);
        app.System.Open("/tmp/c.txt");
        Assert.AreEqual(4, names.Count);
    }

    private static T Read<T>(TestApplication app, Func<T> read)
    {
        T value = default!;
        app.Run(() => value = read());
        return value;
    }
}
