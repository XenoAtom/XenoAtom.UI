// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;
using Settings.Shell;
using Settings.Sources;
using Settings.Views;
using Settings.Words;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace Settings.Tests;

/// <summary>The window of the app with a computer and a machine in memory.</summary>
internal sealed class ViewBench : IDisposable
{
    // The window draws its title, as on each desktop.
    private static readonly TestOptions s_desktop = new() { Features = new TestOptions().Features | PlatformFeatures.WindowParts };
    private static readonly FontCollection s_fonts = CreateFonts();

    public ViewBench(string? page = null, SizeF64? size = null, SettingsLook? look = null, TestThreads threads = TestThreads.One, Action<PracticeSettings>? prepare = null)
    {
        SettingsView view = null!;
        App = new TestApplication(() =>
        {
            var window = CreateWindow(page, size, look, prepare, out view, out var computer, out var machine);
            (Computer, Machine) = (computer, machine);
            return window;
        }, s_desktop with { Threads = threads });
        App.Activate();
        View = view;
        if (prepare is null)
        {
            App.WaitUntil(() => View.Session.Groups.Count == 6 && View.Session.Groups.All(static group => group.IsReady));
        }

        App.FinishMotion();
    }

    public TestApplication App { get; }

    public PracticeSettings Computer { get; private set; } = null!;

    public PracticeSettings Machine { get; private set; } = null!;

    public SettingsView View { get; }

    public GroupEditor Group(string name) => View.Session.Groups.First(group => group.Name == name);

    /// <summary>Waits until a save has ended and its values are shown.</summary>
    public void Settle(string name)
    {
        var source = name.StartsWith("practice", StringComparison.Ordinal) ? Machine : Computer;
        App.WaitUntil(() => !Group(name).IsSaving && Group(name).State!.View == source.GetView(name));
        App.FinishMotion();
    }

    public TestNode Find(Role role, string name) => App.Find(role, name);

    public void Dispose() => App.Dispose();

    public static Window CreateWindow(string? page, SizeF64? size, SettingsLook? look, Action<PracticeSettings>? prepare, out SettingsView view, out PracticeSettings computer, out PracticeSettings machine)
    {
        look ??= new SettingsLook { Theme = "Nocturne" };
        var clock = Application.Current.TimeProvider;
        computer = new PracticeSettings(clock, "This computer", Schemas.Read("look"), Schemas.Read("gallery"));
        computer.ChangeElsewhere("look", GetEdits(look));
        machine = PracticeSettings.CreateMachine(clock);
        machine.Latency = TimeSpan.Zero;
        prepare?.Invoke(machine);
        var window = SettingsWindow.Create(new SeveralSettings(computer, machine), look with { Fonts = new ThemeFonts { Collection = s_fonts } }, page, out view);
        (window.Width, window.Height) = size is { } room ? (room.Width, room.Height) : (900, 640);
        return window;
    }

    private static SettingEdit[] GetEdits(SettingsLook look) =>
    [
        new("language", SettingEditKind.Set, SettingJson.Write(look.Words is HebrewWords ? "עברית" : "English")),
        new("theme", SettingEditKind.Set, SettingJson.Write(look.Theme)),
        new("skin", SettingEditKind.Set, SettingJson.Write(look.Skin == XenoAtom.UI.Rendering.Skin.Default ? "Timbre" : "Draft")),
        new("textSize", SettingEditKind.Set, SettingJson.Write((decimal)(look.TextScale * 100))),
    ];

    /// <summary>The font of the framework has no Hebrew, and each computer another one.</summary>
    private static FontCollection CreateFonts()
    {
        using var stream = typeof(ViewBench).Assembly.GetManifestResourceStream("NotoSansHebrew.ttf")!;
        return FontCollection.FromFaces(FontFace.Load(stream));
    }
}
