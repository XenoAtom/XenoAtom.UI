// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Videos;
using Videos.Capture;
using Videos.Driving;
using Videos.Events;
using Videos.Promo;
using XenoAtom.CommandLine;
using XenoAtom.CommandLine.Terminal;

const string blank = "";

string? eventName = null;
var names = new List<string>();
var sample = "";
var (width, height) = (1280, 720);
var isVisual = false;
string? picture = null;
string? music = null;
double? musicStart = null;
double? from = null;
double? to = null;
double? every = null;
var times = new List<double>();
var browsers = Math.Clamp(Environment.ProcessorCount / 3, 1, 8);
var hasBlur = true;
var isSoundOnly = false;
var port = 0;
var opens = true;
string? output = null;

var commandApp = new CommandApp("videos", "Records the samples of XenoAtom.UI, and makes promotional videos of them", new CommandConfig { OutputFactory = static _ => new TerminalMarkupCommandOutput() })
{
    new CommandUsage(),
    blank,
    "Options:",
    new HelpOption(),
    blank,
    "Videos of the samples:",
    new Command("list", "List the scenarios of an event")
    {
        CreateOptions(),
        (_, _) => Run(_ =>
        {
            CaptureCommands.List(VideoEvents.Find(eventName));
            return Task.CompletedTask;
        }),
    },
    new Command("build", "Build the whole solution in Release, with the samples that are recorded")
    {
        new CommandUsage(),
        new HelpOption(),
        (_, _) => Run(CaptureCommands.BuildAsync),
    },
    new Command("run", "Record scenarios with Tiny Clips, and write their transcripts")
    {
        CreateOptions(),
        CreateNames("record"),
        (_, _) => Run(token => CaptureCommands.RecordAsync(VideoEvents.Find(eventName), names, token)),
    },
    new Command("rehearse", "Play scenarios without a recording, with a picture for each line of the transcript")
    {
        CreateOptions(),
        CreateNames("play"),
        (_, _) => Run(token => CaptureCommands.RehearseAsync(VideoEvents.Find(eventName), names, token)),
    },
    new Command("index", "Write the list of all videos of an event again")
    {
        CreateOptions(),
        (_, _) => Run(_ =>
        {
            Transcripts.WriteIndex(VideoEvents.Find(eventName));
            return Task.CompletedTask;
        }),
    },
    new Command("inspect", "Start a sample or a scenario, and show what is in its window")
    {
        new CommandUsage("Usage: {NAME} [options] <app or scenario> -- <arguments of the app>"),
        blank,
        "Options:",
        { "width=", "Width of the window in its {UNITS}", (int v) => width = v },
        { "height=", "Height of the window in its {UNITS}", (int v) => height = v },
        { "visual", "Show all visuals, also panels", v => isVisual = v is not null },
        { "picture=", "Write a picture of the window to {FILE}", v => picture = v },
        new HelpOption(),
        blank,
        "Arguments:",
        { "<app>", $"The name of a scenario, which is shown as it begins, or a sample: {string.Join(", ", SampleApp.Names)}", v => sample = v! },
        { "<>", "Arguments of the app" },
        (_, rest) => Run(token => CaptureCommands.InspectAsync(VideoEvents.Find(eventName), sample, rest, (width, height), isVisual, picture, token)),
    },
    blank,
    "The promotional video:",
    new Command("preview", "Play the promotional video in the browser, and choose where the music starts")
    {
        CreateOptions(),
        CreateMusicOptions(),
        { "port=", "The {PORT} of the page. Without it, a free one", (int v) => port = v },
        { "no-open", "Only write the address of the page", v => opens = v is null },
        (_, _) => Run(token => PromoCommands.PreviewAsync(VideoEvents.Find(eventName), FindPromo(), port, opens, token)),
    },
    new Command("still", "Write moments of the promotional video as pictures")
    {
        CreateOptions(),
        { "every=", "A picture after each {SECONDS}", (double v) => every = v },
        CreateRangeOptions(),
        blank,
        "Arguments:",
        { "<times>*", "The moments in seconds, such as 7.4", times },
        (_, _) => Run(token => PromoCommands.StillAsync(VideoEvents.Find(eventName), FindPromo(), times, every, CreateRender(), token)),
    },
    new Command("render", "Make the finished promotional video, with the music")
    {
        CreateOptions(),
        CreateMusicOptions(),
        CreateRangeOptions(),
        { "no-blur", "Do not blur fast movements. It is much faster, for a draft", v => hasBlur = v is null },
        { "sound-only", "Keep the pictures of the last finished video, and only change its music", v => isSoundOnly = v is not null },
        { "o|output=", "The {FILE}. Without it, output/<event>/<event>.mp4", v => output = v },
        (_, _) => Run(token => PromoCommands.RenderAsync(VideoEvents.Find(eventName), FindPromo(), CreateRender(), isSoundOnly, output, token)),
    },
    new Command("all", "Do everything: build, record all scenarios, and make the promotional video")
    {
        CreateOptions(),
        CreateMusicOptions(),
        (_, _) => Run(async token =>
        {
            var videoEvent = VideoEvents.Find(eventName);
            await CaptureCommands.BuildAsync(token);
            await CaptureCommands.RecordAsync(videoEvent, [], token);
            if (videoEvent.Promo is not null)
            {
                await PromoCommands.RenderAsync(videoEvent, FindPromo(), CreateRender(), isSoundOnly, output, token);
            }
        }),
    },
};

return await commandApp.RunAsync(args);

CommandGroup CreateOptions() => new()
{
    new CommandUsage(),
    blank,
    "Options:",
    { "e|event=", $"The {{EVENT}}: {string.Join(", ", VideoEvents.All.Select(static one => one.Name))}. Without it, the newest one", v => eventName = v },
    new HelpOption(),
};

PromoVideo FindPromo() => PromoCommands.Find(VideoEvents.Find(eventName), music, musicStart);

RenderOptions CreateRender() => new(browsers, hasBlur, from, to);

CommandGroup CreateMusicOptions() => new()
{
    { "music=", "Another {FILE} with music", v => music = v },
    { "music-start=", "Where the music starts, in {SECONDS}", (double v) => musicStart = v },
};

CommandGroup CreateRangeOptions() => new()
{
    { "from=", "Begin at this moment in {SECONDS}", (double v) => from = v },
    { "to=", "End at this moment in {SECONDS}", (double v) => to = v },
    { "browsers=", "The {NUMBER} of browsers that work at the same time", (int v) => browsers = Math.Max(1, v) },
};

CommandGroup CreateNames(string verb) => new()
{
    blank,
    "Arguments:",
    { "<names>*", $"The scenarios to {verb}, such as gallery-3d-scene or \"gallery-*\". Without one, all", names },
};

static async ValueTask<int> Run(Func<CancellationToken, Task> action)
{
    using var end = new CancellationTokenSource();
    Console.CancelKeyPress += (_, key) =>
    {
        // The settings of Tiny Clips go back, and the sample ends.
        key.Cancel = true;
        end.Cancel();
    };
    try
    {
        await action(end.Token);
        return 0;
    }
    catch (VideosException exception)
    {
        Log.Error(exception.Message);
        return 1;
    }
    catch (OperationCanceledException) when (end.IsCancellationRequested)
    {
        Log.Warn("Canceled");
        return 130;
    }
}
