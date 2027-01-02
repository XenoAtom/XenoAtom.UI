// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Videos.Driving;
using XenoAtom.UI.Mcp;

namespace Videos.Events.Launch_1_0;

/// <summary>The other samples, one video for each.</summary>
internal static class AppScenarios
{
    private const string Nocturne = "Nocturne";
    private const string Aubade = "Aubade";

    // The sample writes what is changed, so it gets a folder of its own, and not that of the user.
    private static readonly string s_settings = Path.Join(Folders.Output, "settings");

    public static Scenario[] All { get; } =
    [
        Create("sheets", "A spreadsheet", "A spreadsheet with formulas, charts of what is selected, and a million rows.", "Sheets", Aubade, [], static async stage =>
        {
            await stage.SayAsync("The budget of a household.");
            await stage.Hand.DragAsync(Target.Window.At(0, 0).Plus(300, 190), (300, 20), (620, 48));
            await stage.SayAsync("The selected cells have a sum and a chart.");
            await stage.Hand.WaitAsync(.5);
            await stage.Hand.PlayAsync(new Gesture().Click(Target.Window.At(0, 0).Plus(335, 398)).Type("3900"));
            await stage.SayAsync("Another salary is written into a cell.");
            await stage.Hand.KeyAsync("Enter");
            await stage.SayAsync("A salary changes, and all sums follow.");
            await stage.Hand.WaitAsync(.5);
            await stage.Hand.ClickAsync(Target.Of("Tab", "Weather"));
            await stage.SayAsync("A sheet with the weather.");
            await stage.Hand.WaitAsync(.5);
            await stage.Hand.ClickAsync(Target.Of("Tab", "Loan"));
            await stage.SayAsync("And one with a loan.");
            await stage.Hand.WaitAsync(.5);
        }),

        Create("files", "A file manager", "A file manager with places, previews, filters and tiles.", "Files", Nocturne, ["--practice"], static async stage =>
        {
            await stage.SayAsync("The home folder.");
            await stage.Hand.ClickAsync(Target.Of("ListItem", "Pictures"));
            await stage.SayAsync("The pictures.");
            await stage.Hand.WaitAsync(.4);
            await stage.Hand.ClickAsync(Target.Of("ListItem", "Lake in the morning.jpg"));
            await stage.SayAsync("A preview of one of them.");
            await stage.Hand.WaitAsync(.5);
            await stage.Hand.PlayAsync(new Gesture().Wheel(Target.Of("List", "Files"), 2).Wait(.1).Wheel(Target.Of("List", "Files"), 2).Wait(.1).Wheel(Target.Of("List", "Files"), 2));
            await stage.SayAsync("More of them.");
            await stage.Hand.ClickAsync(Target.Of("ListItem", "Music"));
            await stage.SayAsync("The music.");
            await stage.Hand.WaitAsync(.5);
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "Folders"));
            await stage.SayAsync("The folders as a tree.");
            await stage.Hand.WaitAsync(.5);
        }),

        Create("editor", "A code editor", "A small IDE with a tree of files, panes that dock, a search and a build.", "Editor", Nocturne, ["--practice"], static async stage =>
        {
            await stage.SayAsync("A project is open.");
            await stage.Hand.KeyAsync("Ctrl+P");
            await stage.Hand.PlayAsync(new Gesture().Type("wave").Wait(.4).Key("Enter"));
            await stage.SayAsync("A search for files opens one of them, with its colors and its outline.");
            await stage.Hand.WaitAsync(.5);
            await stage.Hand.KeyAsync("Ctrl+P");
            await stage.Hand.PlayAsync(new Gesture().Type("table").Wait(.3).Key("Enter"));
            await stage.SayAsync("And another one.");
            await stage.Hand.WaitAsync(.4);
            await stage.Hand.DragAsync(Target.Of("Tab", "TideTable.cs").At(.4, .5), (160, 100), (330, 220));
            await stage.SayAsync("Its tab goes to the side, so both are in view.");
            await stage.Hand.WaitAsync(.5);
            await stage.Hand.KeyAsync("Ctrl+K");
            await stage.Hand.PlayAsync(new Gesture().Type("find").Wait(.5));
            await stage.SayAsync("The command palette finds everything else.");
            await stage.Hand.WaitAsync(.4);
        }),

        Create("system", "A system monitor", "Live processes or services of a machine, with charts that never stop.", "System", Nocturne, ["--practice"], static async stage =>
        {
            await stage.SayAsync("The services of a machine.");
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "Stopped"));
            await stage.SayAsync("Only those that stand still.");
            await stage.Hand.WaitAsync(.5);
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "All"));
            await stage.Hand.ClickAsync(Target.Of("ColumnHeader", "Load"));
            await stage.Hand.ClickAsync(Target.Of("ColumnHeader", "Load"));
            await stage.SayAsync("Those with the most load come first.");
            await stage.Hand.WaitAsync(.6);
            await stage.Hand.ClickAsync(Target.Of("ListItem", "Storage"));
            await stage.SayAsync("The disks of the machine.");
            await stage.Hand.WaitAsync(.6);
            await stage.Hand.ClickAsync(Target.Of("ListItem", "Overview"));
            await stage.SayAsync("And an overview of it.");
            await stage.Hand.WaitAsync(1);
        }, history: 25),

        Create("settings", "Settings made from a schema", "The pages of this app are made from JSON Schema, and each change counts at once.", "Settings", Nocturne, ["--settings-folder", s_settings], static async stage =>
        {
            await stage.SayAsync("The settings of the look.");
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "Draft"));
            await stage.SayAsync("Another skin.");
            await stage.Hand.WaitAsync(.5);
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "Timbre"));
            await stage.Hand.DragAsync(Target.Of("Slider", "Size of texts").At(.17, .5), (60, 0), (30, 0));
            await stage.SayAsync("Larger texts.");
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "Network"));
            await stage.SayAsync("The network of a machine.");
            await stage.Hand.WaitAsync(.6);
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "Display"));
            await stage.SayAsync("And its display.");
            await stage.Hand.WaitAsync(.6);
        }) with { Folder = s_settings },

        Create("looks", "Themes and skins", "Themes, accents and skins change a whole window, or a part of it.", "Looks", Nocturne, [], static async stage =>
        {
            await stage.SayAsync("A small window with a recorder.");
            foreach (var look in new[] { "Aubade", "Green", "Marcato", "Draft", "Draft, light", "Nocturne" })
            {
                await stage.Hand.ClickAsync(Target.Of("Button", look));
                await stage.SayAsync($"The look {look}.");
                await stage.Hand.ClickAsync(Target.Of("Button", "Record"));
                await stage.Hand.WaitAsync(.15);
            }
        }) with { Size = (640, 360) },

        Create("packing", "A list in a hundred lines", "A list for a journey: a complete app with a hundred lines of C#.", "Packing", Aubade, [], static async stage =>
        {
            await stage.SayAsync("What to pack for a journey.");
            await stage.Hand.PlayAsync(new Gesture().Click(Target.Of("CheckBox", "Passport").At(.01, .5)).Click(Target.Of("CheckBox", "Train tickets").At(.01, .5)).Click(Target.Of("CheckBox", "Hiking boots").At(.01, .5)));
            await stage.SayAsync("Three things are packed.");
            await stage.Hand.PlayAsync(new Gesture().Click(Target.Of("TextBox", "New item")).Type("Camera").Key("Enter").Wait(.3).Type("Map").Key("Enter").Wait(.4));
            await stage.SayAsync("Two more come to the list.");
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "To pack"));
            await stage.SayAsync("Only what is not packed yet.");
            await stage.Hand.WaitAsync(.6);
        }) with { Size = (854, 480) },

        Create("counter", "The smallest app", "A value, a text that shows it, and a button that changes it: the first app of the guide.", "Counter", Nocturne, [], static async stage =>
        {
            await stage.SayAsync("A text and a button.");
            var button = Target.Of("Button", "Click");
            await stage.Hand.ClickAsync(button);
            await stage.SayAsync("A click changes the value, and the text follows.");
            for (var i = 0; i < 7; i++)
            {
                await stage.Hand.PlayAsync(new Gesture().Press(button).Wait(.08).Release().Wait(.3));
            }

            await stage.SayAsync("It counts on.");
        }) with { Size = (320, 180) },
    ];

    /// <summary>Creates the scenario of a sample, whose theme is set before the video begins.</summary>
    /// <param name="name">The name of the scenario.</param>
    /// <param name="title">A few words for people.</param>
    /// <param name="description">What it demonstrates.</param>
    /// <param name="app">The sample.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="arguments">The arguments of the sample.</param>
    /// <param name="playAsync">What happens.</param>
    /// <param name="history">The seconds for which the sample runs before the video begins, so that its curves have something to show.</param>
    private static Scenario Create(string name, string title, string description, string app, string theme, string[] arguments, Func<Stage, Task> playAsync, double history = 0) => new(name, title, description, app, playAsync)
    {
        Arguments = arguments,
        PrepareAsync = async stage =>
        {
            await stage.Setup.LookAsync(new LookRequest(Theme: theme));
            await stage.Setup.WaitAsync(history);
        },
    };
}
