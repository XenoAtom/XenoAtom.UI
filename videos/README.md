# Videos

Short videos of the samples, and a promotional video for each launch. All of it is described in code: one program starts the samples, uses them as a person does, records them, and edits the videos into one with music. What it makes is in `output/`, which is not in git.

```sh
cd videos/src
dotnet run -c Release -- all
```

This builds the solution, records all scenarios of the newest event, and makes its promotional video, `output/launch_1_0/launch_1_0.mp4`.

## What it needs

- The .NET SDK of `src/global.json`.
- [Tiny Clips](https://github.com/jamesmontemagno/tiny-clips), which records the windows. It has to run, and its command `tinyclips` has to be paired once: `tinyclips pair`.
- `ffmpeg` and `ffprobe` in the `PATH`.
- Chrome or Edge for the promotional video. The program runs it without a window.
- The fonts and the logo come from `site/` and `img/`.

A video has 1920 x 1080 pixels. The window of a sample has 1280 x 720 units, which are the same pixels on a screen with a scale of 150 %. On another scale the video is resized, which makes its texts softer.

> [!NOTE]
> A recording shows the window on the screen. The program takes a second screen when there is one. Keep the mouse and other windows away from it: when one of them was over the window, the program records the scenario again.

## Commands

`dotnet run -c Release -- <command>` in `videos/src`. Each one has `--help`, and `--event <name>` takes another event than the newest one.

| Command | What it does |
| :--- | :--- |
| `list` | Lists the scenarios of an event |
| `build` | Builds the whole solution in Release, with the samples |
| `run [names]` | Records scenarios, such as `run sheets "gallery-*"`. Without a name, all |
| `rehearse [names]` | Plays scenarios without a recording, and writes a picture for each line of the transcript |
| `index` | Writes the list of all videos again |
| `inspect <scenario or sample>` | Shows what is in a window, with the words with which a scenario finds it |
| `preview` | Plays the promotional video in your browser, and lets you choose where the music starts |
| `still <seconds>` | Writes moments of the promotional video as pictures. `--every 0.5` takes one after each half second |
| `render` | Makes the promotional video. `--no-blur` makes a draft, and `--from` and `--to` only a part. `--sound-only` keeps the pictures and changes the music, in a few seconds |
| `all` | `build`, `run` and `render` |

## What comes out

For the event `launch_1_0`, in `output/launch_1_0/`:

- `README.md`: a list of all videos with what each one demonstrates
- `<scenario>.mp4`, and beside it `<scenario>.md` with the transcript and its times, `<scenario>.jpg` with frames of the video, and `<scenario>.json` with the same for a program
- `launch_1_0.mp4`: the promotional video
- `promo/` and `rehearsals/`: what the program needs on the way

## The music

The music is not in git. An event names its file, its beats in a minute and where it starts, and the cuts of the page are on its beats. Without the file the video is silent.

`preview` shows the whole music below the video. Drag the blue frame to the part that plays; it stops at bars, and with <kbd>Shift</kbd> at beats. The page says the command that renders the video with this start. It keeps the pictures, so it takes only a few seconds. To keep the start, write it into the event, in `MusicStart`.

`--music <file>` takes another music. Its beats have to fit those of the event. The program brings each music to -14 LUFS, as loud as the sites for videos play it.

## More

How to write a scenario, an event and a page is in [AGENTS.md](AGENTS.md).
