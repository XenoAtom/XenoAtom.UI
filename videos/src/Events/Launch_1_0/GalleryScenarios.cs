// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Videos.Driving;

namespace Videos.Events.Launch_1_0;

/// <summary>The most striking pages of the gallery.</summary>
internal static class GalleryScenarios
{
    private const string Nocturne = "nocturne";
    private const string Aubade = "aubade";
    private const string Marcato = "marcato";

    public static Scenario[] All { get; } =
    [
        new("gallery-themes", "One app, many looks", "The same window changes its theme, its accent, its density and its skin while it runs.", "Gallery", static async stage =>
        {
            await stage.SayAsync("The synthesizer of the gallery in Nocturne, the dark theme.");
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "Violet"));
            await stage.SayAsync("A violet accent.");
            await stage.Hand.WaitAsync(.35);
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "Aubade"));
            await stage.SayAsync("Aubade, the light theme.");
            await stage.Hand.WaitAsync(.6);
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "Rose"));
            await stage.Hand.WaitAsync(.35);
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "Marcato"));
            await stage.SayAsync("Marcato, with high contrast.");
            await stage.Hand.WaitAsync(.6);
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "Draft"));
            await stage.SayAsync("The skin Draft draws the same controls as on paper.");
            await stage.Hand.WaitAsync(.7);
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "Nocturne"));
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "Timbre"));
            await stage.SayAsync("Back to Nocturne.");
        }) { Arguments = ["Synthesizer", "--theme", Nocturne] },

        Create("Synthesizer", "A synthesizer of controls", "Dials, faders, meters and a keyboard work together, and every curve follows at once.", Nocturne, 176, static async stage =>
        {
            await stage.SayAsync("A synthesizer with six groups of controls.");
            await stage.Hand.DragAsync(Target.Of("Slider", "Cutoff"), (30, -75), (10, 30), (20, -40));
            await stage.SayAsync("The filter opens, and its curve follows.");
            await stage.Hand.DragAsync(Target.Of("Slider", "Attack").At(.5, .88), (0, -40));
            await stage.SayAsync("A slower attack of the envelope.");
            await stage.Hand.DragAsync(Target.Of("Slider", "Volume"), (20, -60));
            await stage.SayAsync("More volume, and a few notes on the keys.");
            var gesture = new Gesture();
            foreach (var key in new[] { "C 4", "E 4", "G 4", "B 4", "G 4" })
            {
                var target = Target.Of("Button", key).At(.5, .85);
                gesture.Move(target).Press(target).Wait(.16).Release();
            }

            await stage.Hand.PlayAsync(gesture);
            await stage.SayAsync("The needles fall back.");
        }),

        Create("3D scene", "A 3D engine in the window", "A 3D engine draws into the frame of the window, and ordinary controls change its objects.", Nocturne, 175, static async stage =>
        {
            var view = Target.Of("Image", "Studio").At(.25, .85);
            await stage.SayAsync("The scene of a 3D engine, with controls above it.");
            await stage.Hand.DragAsync(view, (240, -10), (420, 30));
            await stage.SayAsync("A drag turns the camera.");
            await stage.Hand.ClickAsync(Target.Of("ListItem", "Glazed ball"));
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "#ee5d6c"));
            await stage.SayAsync("The ball is selected, and becomes red.");
            await stage.Hand.DragAsync(Target.Of("Slider", "Size").At(.55, .5), (110, 0));
            await stage.SayAsync("It grows.");
            await stage.Hand.ClickAsync(Target.Of("Button", "Turn the objects"));
            await stage.SayAsync("All objects turn.");
            await stage.Hand.DragAsync(view, (-10, -60), (300, -90));
            await stage.Hand.WaitAsync(.4);
        }),

        Create("Windows", "A desk of windows", "Notes, tools and dialogs are windows, in an area of another window or on the screen.", Aubade, 200, static async stage =>
        {
            await stage.SayAsync("A desk with a picture, letters and a note.");
            await stage.Hand.DragAsync(Target.Of("Window", "Letters").At(.3, .07), (200, -40), (300, -90));
            await stage.SayAsync("The letters move in front.");
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "Northern light"));
            await stage.SayAsync("Another photo, and its window follows.");
            await stage.Hand.DragAsync(Target.Of("Window", "Northern light").At(.5, .07), (110, 50));
            await stage.Hand.ClickAsync(Target.Of("Button", "Player"));
            await stage.SayAsync("A player opens.");
            await stage.Hand.WaitAsync(.5);
            await stage.Hand.ClickAsync(Target.Of("Button", "Side by side"));
            await stage.SayAsync("All windows find a place side by side.");
            await stage.Hand.WaitAsync(.5);
        }),

        Create("Line chart", "A line chart", "Lines show and hide, areas fill, and the values follow the pointer.", Nocturne, 190, static async stage =>
        {
            var chart = Target.Of("Chart", "Memory");
            await stage.SayAsync("The memory of four programs.");
            await stage.Hand.PlayAsync(new Gesture().Move(chart.At(.15, .5)).Move(chart.At(.45, .45)).Move(chart.At(.7, .5)));
            await stage.SayAsync("The values under the pointer.");
            await stage.Hand.ClickAsync(Target.Of("Switch", "IsFilled"));
            await stage.SayAsync("The areas are filled.");
            await stage.Hand.WaitAsync(.3);
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "Last hour"));
            await stage.SayAsync("Only the last hour.");
            await stage.Hand.WaitAsync(.4);
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "All"));
            var requests = Target.Of("Chart", "Requests");
            await stage.Hand.PlayAsync(new Gesture().Move(requests.At(.3, .5)).Move(requests.At(.6, .5)).Move(requests.At(.85, .5)));
            await stage.SayAsync("A chart of a whole day, with its own readout.");
        }),

        Create("Line chart", "A million points", "A chart with a million points zooms without a pause, and another one shows the network as it is now.", Nocturne, 790, static async stage =>
        {
            var chart = Target.Of("Chart", "Sound");
            await stage.SayAsync("A sound of a million points, above a live chart of the network.");
            await stage.Hand.PlayAsync(new Gesture().Move(chart.At(.35, .5)).Wait(.2));
            for (var i = 0; i < 9; i++)
            {
                await stage.Hand.PlayAsync(new Gesture().Wheel(chart.At(.35, .5), -1, 1, "Control").Wait(.1));
            }

            await stage.SayAsync("The wheel zooms into the waves.");
            await stage.Hand.DragAsync(chart.At(.35, .5), (-130, 0), (120, 0));
            await stage.SayAsync("A drag moves through the sound.");
            for (var i = 0; i < 9; i++)
            {
                await stage.Hand.PlayAsync(new Gesture().Wheel(chart.At(.5, .5), 1, 1, "Control").Wait(.07));
            }

            await stage.SayAsync("Back to all of it.");
            await stage.Hand.WaitAsync(.4);
        }, "gallery-million-points"),

        Create("Bar chart", "A bar chart", "Bars stand side by side, on each other or sideways, and glide from one to the other.", Aubade, 190, static async stage =>
        {
            var chart = Target.Of("Chart", "Revenue");
            await stage.SayAsync("The revenue of eight quarters.");
            await stage.Hand.PlayAsync(new Gesture().Move(chart.At(.3, .6)).Move(chart.At(.8, .5)));
            await stage.Hand.ClickAsync(Target.Of("Switch", "IsStacked"));
            await stage.SayAsync("The bars stand on each other.");
            await stage.Hand.WaitAsync(.5);
            await stage.Hand.ClickAsync(Target.Of("Switch", "IsHorizontal"));
            await stage.SayAsync("And lie on their side.");
            await stage.Hand.WaitAsync(.5);
            await stage.Hand.ClickAsync(Target.Of("Switch", "HasPatterns"));
            await stage.SayAsync("With patterns, for people who do not see the colors.");
            await stage.Hand.WaitAsync(.4);
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "Asia"));
            await stage.SayAsync("Without Asia.");
            await stage.Hand.WaitAsync(.4);
        }),

        Create("Gauge", "Gauges", "A gauge has marks, a band or a needle, in any arc and with any colors.", Nocturne, 190, static async stage =>
        {
            await stage.SayAsync("Gauges for the memory of a computer.");
            await stage.Hand.ClickAsync(Target.Of("Button", "Open a file"));
            await stage.Hand.ClickAsync(Target.Of("Button", "Open a file"));
            await stage.SayAsync("More files, and the rings grow.");
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "Blend"));
            await stage.SayAsync("The colors blend.");
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "Needle"));
            await stage.SayAsync("With a needle.");
            await stage.Hand.WaitAsync(.2);
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "Band"));
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "Ring"));
            await stage.SayAsync("As a ring.");
            await stage.Hand.WaitAsync(.4);
            await stage.Hand.ClickAsync(Target.Of("Button", "Close all"));
            await stage.SayAsync("All files are closed.");
            await stage.Hand.WaitAsync(.4);
        }),

        Create("Canvas", "A plan to move things in", "Furniture on a plan and the steps of a project are nodes that people move.", Nocturne, 190, static async stage =>
        {
            await stage.SayAsync("The plan of a living room, and the plan of a project.");
            await stage.Hand.DragAsync(Target.Of("Group", "Sofa"), (-60, -60), (-120, -130));
            await stage.SayAsync("The sofa goes to the other wall.");
            await stage.Hand.DragAsync(Target.Of("Group", "Table"), (60, 20));
            await stage.Hand.DragAsync(Target.Of("Group", "Plant"), (240, -20), (290, 10));
            await stage.SayAsync("The table and the plant move too.");
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "50 cm"));
            await stage.SayAsync("A grid of half a metre.");
            await stage.Hand.DragAsync(Target.Of("Group", "Chair"), (30, 110));
            await stage.Hand.WaitAsync(.3);
        }),

        Create("Canvas", "A page to draw on", "The app takes the pointer and draws lines in several colors.", Aubade, 830, static async stage =>
        {
            var page = Target.Of("Image", "Page");
            await stage.SayAsync("A page with a few lines.");
            await stage.Hand.ClickAsync(Target.Of("Button", "Clear"));
            await stage.Hand.DragAsync(page.At(.12, .7), (30, -100), (60, -10), (90, -100), (120, 0));
            await stage.SayAsync("A line in blue.");
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "Orange"));
            await stage.Hand.DragAsync(page.At(.45, .3), (40, 90), (80, 0), (120, 90), (160, 0));
            await stage.SayAsync("One in orange.");
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "Violet"));
            await stage.Hand.DragAsync(page.At(.1, .88), (220, -14), (460, 6));
            await stage.SayAsync("And a violet one below.");
        }, "gallery-sketch"),

        Create("Canvas", "A person and an agent", "An agent uses the same window as a person, at the same time and with a pointer of its own.", Nocturne, 190, static async stage =>
        {
            await stage.SayAsync("A person is at work.");
            await stage.Hand.DragAsync(Target.Of("Group", "Sofa"), (-60, -60), (-120, -130));
            var agent = await stage.AddHandAsync("Agent");
            await stage.SayAsync("An agent comes in, through the endpoint of the app.");
            await Task.WhenAll(MovePlanAsync(agent), MoveRoomAsync(stage.Hand));
            await stage.SayAsync("Both have done their part.");

            static async Task MovePlanAsync(Hand agent)
            {
                await agent.DragAsync(Target.Of("Button", "Help pages"), (20, 60), (40, 90));
                await agent.DragAsync(Target.Of("Button", "Payments"), (-10, 60), (-16, 100));
                await agent.DragAsync(Target.Of("Button", "Interviews"), (110, 0), (170, 6));
                await agent.ClickAsync(Target.Of("Button", "Design"));
            }

            static async Task MoveRoomAsync(Hand person)
            {
                await person.DragAsync(Target.Of("Group", "Table"), (60, 20));
                await person.DragAsync(Target.Of("Group", "Plant"), (240, -20), (290, 10));
                await person.DragAsync(Target.Of("Group", "Chair"), (30, 110));
            }
        }, "gallery-agents"),

        Create("Tiles", "Tiles and a wall of pictures", "Pictures stand side by side, or fill a wall where each keeps its shape.", Nocturne, 190, static async stage =>
        {
            await stage.SayAsync("The photos of a folder.");
            await stage.Hand.ClickAsync(Target.Of("ListItem", "Harbor at dusk"));
            await stage.Hand.PlayAsync(new Gesture().Click(Target.Of("ListItem", "Northern light"), modifiers: "Control"));
            await stage.SayAsync("Two are selected.");
            await stage.Hand.ClickAsync(Target.Of("Switch", "As a wall"));
            await stage.SayAsync("They become a wall, in which each photo keeps its shape.");
            await stage.Hand.WaitAsync(.6);
            await WheelAsync(stage, Target.Of("List", "Photos"), 1, 5);
            await stage.SayAsync("Sixty photos scroll by.");
            await WheelAsync(stage, Target.Of("List", "Photos"), 1, 5);
            await WheelAsync(stage, Target.Of("List", "Photos"), -1, 6);
        }),

        Create("Drag and drop", "Drag and drop", "Pictures, colors and songs go where the user drops them.", Nocturne, 195, static async stage =>
        {
            var board = Target.Window.At(0, 0);
            await stage.SayAsync("A board that takes things, and two evenings with songs.");
            await stage.Hand.DragAsync(Target.Of("ListItem", "Red dunes"), (30, 120), (80, 270));
            await stage.SayAsync("A photo lands on the board.");
            await stage.Hand.DragAsync(Target.Of("ListItem", "Harbor at dusk"), board.Plus(300, 500));
            await stage.Hand.DragAsync(Target.Of("ListItem", "Coral"), board.Plus(480, 420));
            await stage.SayAsync("Another one, and a color.");
            await stage.Hand.DragAsync(Target.Of("ListItem", "Slow Tide"), Target.Of("ListItem", "Summer Static").At(.5, .1));
            await stage.SayAsync("A song goes to another day.");
            await stage.Hand.WaitAsync(.4);
        }),

        Create("Dock view", "Panes that dock", "Documents and tools are panes that the user drags to another place.", Marcato, 195, static async stage =>
        {
            await stage.SayAsync("Two documents, and tools around them.");
            await stage.Hand.DragAsync(Target.Of("Tab", "Names.cs").At(.4, .5), (20, 60), (70, 120));
            await stage.SayAsync("A tab is dragged, and the view shows where it lands.");
            await stage.Hand.WaitAsync(.4);
            await stage.Hand.DragAsync(Target.Of("Tab", "Problems").At(.4, .5), (-150, -120), (-250, -150));
            await stage.SayAsync("A tool goes to the others at the left.");
            await stage.Hand.WaitAsync(.4);
            await stage.Hand.DragAsync(Target.Of("Splitter", "Resize"), (60, 0));
            await stage.SayAsync("The panes share the room in another way.");
        }),

        Create("Spinner", "Spinners", "Sixteen ways to say that something is going on.", Nocturne, 190, static async stage =>
        {
            await stage.SayAsync("Sixteen spinners, all at once.");
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "Equalizer"));
            await stage.SayAsync("The equalizer, and then others.");
            await stage.Hand.WaitAsync(.6);
            foreach (var name in new[] { "Wave", "Voice", "Ripple", "Duet", "Orbit" })
            {
                await stage.Hand.ClickAsync(Target.Of("ToggleButton", name));
                await stage.Hand.WaitAsync(.45);
            }
        }),

        Create("SVG", "Drawings from SVG files", "Drawings are shapes and not pixels, so they stay sharp at any size.", Nocturne, 190, static async stage =>
        {
            await stage.SayAsync("A lighthouse from an SVG file.");
            await stage.Hand.DragAsync(Target.Of("Slider", "Zoom").At(.06, .5), (30, 0), (75, 0), (8, 0));
            await stage.SayAsync("It is sharp at each size.");
            await stage.Hand.WaitAsync(.3);
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "Parrot"));
            await stage.SayAsync("A parrot.");
            await stage.Hand.WaitAsync(.5);
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "Rocket"));
            await stage.SayAsync("A rocket.");
            await stage.Hand.WaitAsync(.5);
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "Flowers"));
            await stage.SayAsync("And flowers.");
            await stage.Hand.WaitAsync(.4);
        }, "gallery-svg"),

        Create("Scope", "Live values", "A curve moves smoothly with the display while its values arrive from another thread.", Nocturne, 190, static async stage =>
        {
            await stage.SayAsync("The load of a processor as it is now.");
            await stage.Hand.MoveAsync(Target.Of("ToggleButton", "Pause"));
            await stage.Hand.WaitAsync(1.6);
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "Pause"));
            await stage.SayAsync("It waits.");
            await stage.Hand.WaitAsync(.9);
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "Pause"));
            await stage.SayAsync("And goes on.");
            await stage.Hand.WaitAsync(1.6);
        }),

        Create("Dial", "Dials", "A dial turns under the hand, in three kinds and many colors.", Nocturne, 190, static async stage =>
        {
            var dial = Target.Of("Slider", "Mix");
            await stage.SayAsync("A dial.");
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "160"));
            await stage.Hand.DragAsync(dial, (0, 50), (0, -20));
            await stage.SayAsync("It is large, and turns with the hand.");
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "Lights"));
            await stage.SayAsync("With lights around it.");
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "Blend"));
            await stage.Hand.DragAsync(dial, (0, 60), (0, -40));
            await stage.SayAsync("In colors that blend.");
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "Ring"));
            await stage.Hand.DragAsync(dial, (0, 40), (0, -10));
            await stage.SayAsync("As a ring.");
        }),

        Create("Color picker", "A color picker", "A color comes from an area, a strip, sliders or a text, in four models.", Nocturne, 150, static async stage =>
        {
            await stage.SayAsync("A button with a color, and a text that has it.");
            await stage.Hand.ClickAsync(Target.Of("ColorPicker", "Accent").Last());
            await stage.SayAsync("The panel opens.");
            await stage.Hand.DragAsync(Target.Of("Slider", "Hue strip").Last().At(.5, .4), (0, -30), (0, 25), (0, -10));
            await stage.SayAsync("Another hue, and the text changes with it.");
            await stage.Hand.DragAsync(Target.Of("Slider", "Saturation and brightness").Last().At(.67, .2), (70, 20), (30, -10));
            await stage.SayAsync("More saturation.");
            await stage.Hand.DragAsync(Target.Of("Slider", "Red").Last(), (-60, 0), (40, 0));
            await stage.SayAsync("And less red.");
            await stage.Hand.KeyAsync("Escape");
            await stage.Hand.WaitAsync(.4);
        }),

        Create("Command palette", "The command palette", "Every command of an app is a few letters away.", Nocturne, 0, static async stage =>
        {
            await stage.SayAsync("A page with a palette.");
            await stage.Hand.ClickAsync(Target.Of("Button", "Find a command"));
            await stage.SayAsync("The palette opens, as with Ctrl+K.");
            await stage.Hand.WaitAsync(.5);
            await stage.Hand.PlayAsync(new Gesture().Type("res").Wait(.5).Key("Down").Wait(.25).Key("Down").Wait(.25).Key("Down").Wait(.3).Key("Up").Wait(.3));
            await stage.SayAsync("Three letters find the commands.");
            await stage.Hand.KeyAsync("Enter");
            await stage.SayAsync("The command has run.");
            await stage.Hand.WaitAsync(.5);
        }),

        Create("Document flow", "Documents", "A long page of text, code, pictures and controls, which people select and copy.", Aubade, 190, static async stage =>
        {
            var document = Target.Of("Document").Nth(0);
            await stage.SayAsync("An article with a picture.");
            await stage.Hand.DragAsync(document.At(.05, .085), (460, 50));
            await stage.SayAsync("The text is selected.");
            await WheelAsync(stage, document, 1, 6);
            await stage.SayAsync("The page goes on, with code.");
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "Lists"));
            await stage.Hand.WaitAsync(.5);
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "Code"));
            await stage.Hand.WaitAsync(.5);
            await stage.Hand.ClickAsync(Target.Of("ToggleButton", "Controls"));
            await stage.SayAsync("Another page has controls among its texts.");
            await stage.Hand.WaitAsync(.5);
        }),

        Create("Motion", "Motion", "Rows make room, and all times are notes, so they fit each other.", Nocturne, 260, static async stage =>
        {
            await stage.SayAsync("A list of tracks.");
            await stage.Hand.ClickAsync(Target.Of("Button", "Add"));
            await stage.Hand.ClickAsync(Target.Of("Button", "Add"));
            await stage.Hand.ClickAsync(Target.Of("Button", "Add"));
            await stage.SayAsync("New rows come in, and the others make room.");
            await stage.Hand.WaitAsync(.3);
            await stage.Hand.ClickAsync(Target.Of("Button", "Go"));
            await stage.SayAsync("A sixteenth, an eighth and a quarter.");
            await stage.Hand.WaitAsync(.8);
            await stage.Hand.ClickAsync(Target.Of("Button", "Go"));
            await stage.Hand.WaitAsync(.6);
            await stage.Hand.ClickAsync(Target.Of("ListItem", "Snare"));
            await stage.Hand.ClickAsync(Target.Of("Button", "Remove"));
            await stage.Hand.ClickAsync(Target.Of("Button", "Remove"));
            await stage.SayAsync("Rows go, and the others close up.");
            await stage.Hand.WaitAsync(.4);
        }),

        Create("Tree", "Trees", "Projects with their tasks: each row has signs, a second line, and buttons that appear under the pointer.", Nocturne, 200, static async stage =>
        {
            await stage.SayAsync("Projects and their tasks.");
            await stage.Hand.ClickAsync(Target.Of("CheckBox", "Move labels that lie on each other"));
            await stage.Hand.ClickAsync(Target.Of("CheckBox", "Try it with a month of 28 days"));
            await stage.SayAsync("All steps of a task are done.");
            await stage.Hand.ClickAsync(Target.Of("Button", "Mark as done"));
            await stage.SayAsync("So is the task.");
            await stage.Hand.WaitAsync(.5);
            await stage.Hand.ClickAsync(Target.Of("TreeItem", "Harbor map"));
            await stage.SayAsync("The next one.");
            await stage.Hand.WaitAsync(.3);
            await stage.Hand.ClickAsync(Target.Of("TreeItem", "Chart Room").At(.02, .5));
            await stage.Hand.WaitAsync(.3);
            await stage.Hand.ClickAsync(Target.Of("TreeItem", "Crew List").At(.02, .5));
            await stage.SayAsync("A project closes, and another one opens.");
            await stage.Hand.WaitAsync(.4);
        }),

        Create("Data grid", "A hundred thousand rows", "A data grid scrolls through a hundred thousand rows, sorts them, and sums them up.", Nocturne, 190, static async stage =>
        {
            var grid = Target.Of("Grid", "Files");
            await stage.SayAsync("A grid with a hundred thousand files.");
            await WheelAsync(stage, grid, 3, 4);
            await stage.Hand.DragAsync(Target.Of("ScrollBar").Nth(0).At(.5, .05), (0, 60), (0, 120), (0, 90));
            await stage.SayAsync("The rows fly by.");
            await stage.Hand.ClickAsync(Target.Of("ColumnHeader", "Size").Nth(0));
            await stage.SayAsync("Sorted by size.");
            await stage.Hand.ClickAsync(Target.Of("Switch", "ShowsFilters"));
            await stage.Hand.ClickAsync(Target.Of("Switch", "ShowsFooter"));
            await stage.SayAsync("With filters above, and sums below.");
            await stage.Hand.PlayAsync(new Gesture().Click(grid.At(.25, .2)).Wait(.1).Type("77"));
            await stage.SayAsync("Only the names with 77 stay.");
            await stage.Hand.WaitAsync(.6);
        }),

        Create("Cell grid", "A million cells", "A grid of cells for a spreadsheet, here with a hundred years of water temperatures.", Nocturne, 190, static async stage =>
        {
            var grid = Target.Of("Grid", "Water temperature");
            await stage.SayAsync("The temperature of the water, each hour since 1913.");
            await WheelAsync(stage, grid, 3, 4);
            await stage.Hand.DragAsync(Target.Of("ScrollBar").Nth(0).At(.5, .05), (0, 90), (0, 200), (0, 150));
            await stage.SayAsync("A million rows.");
            await stage.Hand.DragAsync(grid.At(.4, .3), (70, 60), (190, 120));
            await stage.SayAsync("Some of them are selected.");
            await stage.Hand.DragAsync(Target.Of("Grid", "Rain").At(.3, .25), (100, 40), (230, 90));
            await stage.SayAsync("Another grid sums up the rain of the selected cells.");
            await stage.Hand.WaitAsync(.3);
        }),

        Create("Code editor", "A code editor", "An editor with colors, problems, folds and several carets, as a control.", Nocturne, 200, static async stage =>
        {
            await stage.SayAsync("An editor with the problems of the code.");
            await stage.Hand.ClickAsync(Target.Of("Button", "Next problem"));
            await stage.SayAsync("The next problem.");
            await stage.Hand.WaitAsync(.7);
            await stage.Hand.PlayAsync(new Gesture().Click(Target.Window.At(0, 0).Plus(1100, 315)).Key("End").Key("Enter").Type("Console.WriteLine(file.Name);"));
            await stage.SayAsync("A new line, in its colors with each letter.");
            await stage.Hand.ClickAsync(Target.Of("RadioButton", "Dark+"));
            await stage.SayAsync("The other editor takes the theme Dark+.");
            await stage.Hand.WaitAsync(.5);
        }),

        Create("Icons", "Icons", "Icons in the color of the text, and a search that finds them.", Marcato, 130, static async stage =>
        {
            await stage.SayAsync("All icons.");
            await stage.Hand.PlayAsync(new Gesture().Move(Target.Of("Button", "Bug")).Move(Target.Of("Button", "ChartPie")));
            await stage.Hand.PlayAsync(new Gesture().Click(Target.Of("TextBox", "Find an icon")).Type("chart").Wait(.8));
            await stage.SayAsync("A search for charts.");
            await stage.Hand.PlayAsync(new Gesture().Key("Ctrl+A").Type("chevron").Wait(.8));
            await stage.SayAsync("And one for chevrons.");
            await stage.Hand.PlayAsync(new Gesture().Key("Ctrl+A").Key("Delete").Wait(.5));
            await stage.SayAsync("All of them again.");
        }),

        Create("Meter", "Meters", "Ten looks for a level, each with colors that warn.", Nocturne, 210, static async stage =>
        {
            await stage.SayAsync("A level in ten looks.");
            await stage.Hand.ClickAsync(Target.Of("Button", "Open a file"));
            await stage.Hand.ClickAsync(Target.Of("Button", "Open a file"));
            await stage.Hand.ClickAsync(Target.Of("Button", "Open a file"));
            await stage.SayAsync("More memory is in use.");
            foreach (var name in new[] { "Blocks", "Leaning", "Dots", "Marks" })
            {
                await stage.Hand.ClickAsync(Target.Of("ToggleButton", name));
                await stage.Hand.WaitAsync(.4);
            }

            await stage.SayAsync("Another look for the large one.");
            await stage.Hand.ClickAsync(Target.Of("Button", "Close all"));
            await stage.Hand.WaitAsync(.5);
        }),
    ];

    /// <summary>Creates a scenario for a page that fills the whole window.</summary>
    /// <param name="page">The page of the gallery.</param>
    /// <param name="title">A few words for people.</param>
    /// <param name="description">What it demonstrates.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="scroll">How far the page is scrolled when the video begins, such as past its title.</param>
    /// <param name="playAsync">What happens.</param>
    /// <param name="name">The name of the scenario, when it is not that of the page.</param>
    private static Scenario Create(string page, string title, string description, string theme, double scroll, Func<Stage, Task> playAsync, string? name = null) =>
        new(name ?? $"gallery-{page.ToLowerInvariant().Replace(' ', '-')}", title, description, "Gallery", playAsync)
        {
            Arguments = [page, "--theme", theme],
            PrepareAsync = async stage =>
            {
                // The panel for the look goes, and the list of pages.
                await stage.Setup.ActAsync(Target.Of("ToggleButton", "Look"), "Toggle");
                await stage.Setup.OverrideAsync(Target.OfType("Plate"), "IsVisible", "False");
                if (scroll > 0)
                {
                    await stage.Setup.WaitAsync(.4);
                    await stage.Setup.SetAsync(Target.Of("ScrollArea"), "Offset", string.Create(CultureInfo.InvariantCulture, $"0, {scroll}"));
                }
            },
        };

    /// <summary>Turns the wheel again and again, as a finger does.</summary>
    private static Task WheelAsync(Stage stage, Target target, double delta, int count)
    {
        var gesture = new Gesture();
        for (var i = 0; i < count; i++)
        {
            gesture.Wheel(target, delta).Wait(.07);
        }

        return stage.Hand.PlayAsync(gesture);
    }
}
