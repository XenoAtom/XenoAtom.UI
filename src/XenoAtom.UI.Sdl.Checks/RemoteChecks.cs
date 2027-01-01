// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>An app with a real window in another process, which a test or an agent drives through its endpoint.</summary>
internal static class RemoteChecks
{
    /// <summary>The argument with which this program is the app.</summary>
    public const string AppArgument = "remote-app";

    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("remote", IsDrivenFromOutside)];

    public static void RunApp(bool isSoftware) => Application.Run(Renderers.Create(isSoftware), static () =>
    {
        McpEndpoint.Start(Application.Current);
        var host = new State<string>("localhost");
        var count = new State<int>(0);
        return new Window("Remote")
        {
            Width = 420,
            Height = 320,
            Content = new ScrollViewer(new VStack(
                new TextBox().Text(host).Name("Host"),
                new PasswordBox { Name = "Password" },
                new Button("Save").Click(() => count.Value++),
                new TextBlock(() => $"Saved {host.Value} {count.Value} times"),
                new Plate { Height = 400 },
                new Button("Leave").Click(Application.Current.Shutdown)).Spacing(8).Padding(16)),
        };
    });

    private static void IsDrivenFromOutside(CheckOptions options)
    {
        using var app = RemoteApplication.Start(typeof(RemoteChecks).Assembly.Location, options.IsSoftware ? ["--app", AppArgument, "--software"] : ["--app", AppArgument]);
        var host = app.Find(Role.TextBox, "Host");
        host.Fill("melody");
        host.Click();
        app.PressKey(Key.End);
        app.Type(".local");
        CheckRun.AreEqual("melody.local", host.Value);
        app.Find(Role.PasswordBox, "Password").Fill("hunter2");
        app.Find(Role.Button, "Save").Click();
        app.Find(Role.Button, "Save").DoubleClick();
        app.Find(Role.Text, "Saved melody.local 3 times");
        app.FinishMotion();
        var picture = app.Capture();
        if (options.Pictures is { } folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, $"{options.Name}.png"), picture.Encode(new PngEncodeOptions()));
        }

        var window = app.FindWindow("Remote");
        CheckRun.AreEqual(new Size32((int)Math.Round(window.Size.Width * window.Scale), (int)Math.Round(window.Size.Height * window.Scale)), picture.Size);

        foreach (var size in new[] { new SizeF64(300, 200), new SizeF64(640, 480), window.Size })
        {
            window.Resize(size);
            app.Find(Role.TextBox, "Host");
        }

        // It is scrolled away, and comes into view first.
        app.Find(Role.Button, "Leave").Click();
        CheckRun.IsTrue(!app.IsRunning, "The app has ended with its last window.");
    }
}
