---
name: promo-videos
description: Records videos of the XenoAtom.UI samples and makes the promotional video of a release, with the program in videos/src. Use to add or change a scenario, to record the samples again after a change, to start the videos of a new version, or to edit or render a promotional video.
---

# Videos of the samples and of a release

All of it is code in `videos/`. Read `videos/README.md` for the commands and `videos/AGENTS.md` for how to write scenarios and pages before you change something.

```sh
dotnet build videos/src -c Release
videos/src/bin/Release/net11.0/videos list
```

- **A new scenario**: `inspect` the sample, write the scenario, `rehearse` it, look at the pictures, then `run` it and look at its `.jpg`.
- **After a change of the library**: `build`, then `run` for the scenarios that show it, then `render`.
- **A new release**: add an event in `videos/src/Events/` and a page in `videos/promos/`. Begin with a copy of the last ones.
- **The promotional video**: `still --every 0.5` and look at the pictures, `render --no-blur` for a draft, `render` for the finished one. The user chooses the start of the music with `preview`, and `render --sound-only --music-start <seconds>` takes it without new pictures.

`run` films the screen of the user for about ten seconds for each scenario. Tell them before you record many. Run `run` and `render` as background jobs: they take minutes.

Never commit `videos/output/` or the music.
