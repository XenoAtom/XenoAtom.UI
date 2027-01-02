# Videos

What the program does and its commands are in [README.md](README.md). This is for who changes it. The rules for the whole repository are in [`../AGENTS.md`](../AGENTS.md).

## Where things are

| Path | What it is |
| :--- | :--- |
| `src/Events/<Event>/` | An event: its scenarios, and the facts about its promotional video |
| `src/Driving/` | Starts a sample and uses it through the endpoint for agents of `XenoAtom.UI.Mcp` |
| `src/Capture/` | Records with Tiny Clips, and writes transcripts |
| `src/Promo/` | Serves the page to a browser, and renders it frame by frame |
| `promos/shared/` | What all pages use: the time in beats, scenes, clips, the player |
| `promos/<event>/` | The page of one promotional video |
| `output/` | What comes out. Not in git |

The project is in no solution, so the build of the library does not need it. It uses the library from its sources.

## A scenario

A scenario is a record with a name, a title, one sentence that says what it demonstrates, a sample, and what a person does:

```csharp
Create("Gauge", "Gauges", "A gauge has marks, a band or a needle, in any arc and with any colors.", Nocturne, 150, static async stage =>
{
    await stage.SayAsync("A gauge with its properties.");
    await stage.Hand.DragAsync(Target.Of("Slider", "Value").At(.5, .5), (90, 0), (-60, 0));
    await stage.SayAsync("The needle follows.");
}),
```

1. `inspect Gallery -- Gauge --theme nocturne` lists the roles and names in the window, and `--picture file.png` shows it.
2. Write the scenario. `stage.Hand` has the pointer that the viewer sees. `stage.Setup` has none, and is for what comes before the video. Each `SayAsync` is a line of the transcript: it says what is in the picture from now on.
3. `rehearse <name>`, and look at the pictures in `output/<event>/rehearsals/<name>/`. Is something cut off, or did a click miss?
4. `run <name>`, and look at `output/<event>/<name>.jpg`, which has frames of the whole video.

- A video takes from 5 to 10 seconds. Something happens in each second.
- Find controls by role and name, as a screen reader does. Coordinates only where nothing has a name, such as in a canvas.
- A sample must not show or change files of the user. `Files`, `Editor` and `System` have `--practice`, and `Settings` gets a folder of its own.
- Rehearsals run several at a time, with their windows over each other. The app skips motions then, so the times are only about right.

## An event

Add `src/Events/<Event>/<Event>Event.cs` with a `VideoEvent`, and add it at the end of `VideoEvents.All`: the last one is the default. An event can use scenarios of an earlier one, and then records them again with the samples of today.

## A promotional video

`promos/<event>/index.html` has a `<div id="frame">` of 1920 x 1080 pixels with a `<section>` for each scene. Its script calls `start(promo => …)` of `/shared/promo.js` and adds the scenes, whose times are in bars of the music:

```js
promo.scene("#logo", 4, 5.5, (time, length) => {
  logo.style.transform = `scale(${lerp(1.7, 1, progress(time, 0, .45, ease.outExpo))})`;
});
promo.blur(4, 4.25);
```

- **A scene is a function of its time.** It gives its elements their places for one moment, and nothing else: no CSS animation, no timer, no `Math.random()`. Several browsers render parts of the video, and each one begins somewhere else.
- A clip of a scenario comes with `promo.clip(element, "gallery-gauge")`, and `clip.at(seconds)` asks for one of its moments. For many clips at once take `{ isSmall: true }`.
- `promo.blur(from, to)` says where something moves fast. Each frame is mixed from eight pictures there, as a camera does, which takes eight times as long.
- Cuts belong on beats, and the largest ones on the hits of the music.

Look at it with `preview` while you work, and with `still --every 0.5` when you cannot see a browser: `output/<event>/promo/stills/all.jpg` has all pictures. Look at single ones too, in full size. `render --no-blur --from 7 --to 12` makes a fast draft of a part.

Say only what is true of the release. The features are in the `readme.md` of the library.
