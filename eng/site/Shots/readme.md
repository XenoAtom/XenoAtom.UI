# The pictures of the website

This program takes every picture of an app or a control on the website. It runs the app without a window, does what a person would do, and draws it once more for each size, so nobody edits a picture by hand.

```sh
dotnet run --project eng/site/Shots -c Release -- take                # all pictures. It also removes files that no shot makes any more
dotnet run --project eng/site/Shots -c Release -- take files editor   # only these
dotnet run --project eng/site/Shots -c Release -- take files --raw /tmp/raw   # with PNG files, to look at
dotnet run --project eng/site/Shots -c Release -- data                # no pictures, only the data and the menus of the controls and the samples, and the code on the front page
dotnet run --project eng/site/Shots -c Release -- icons               # only the icons of the samples
```

It needs `cwebp` and `img2webp` in the `PATH`: `brew install webp`, `apt install webp`, or for Windows the [archive of Google](https://developers.google.com/speed/webp/download).

- **A shot** is a few lines of code: a name, a window, and the steps before the picture. `AppShots.cs` has those of the sample apps, and `SampleShots.cs` those of the small samples. Add a file for another part of the site, and name it in `ShotList.cs`.
- **The front page** has a row of screens, which `ScreenShots.cs` lists with their texts. `site/AGENTS.md` says how to add one.
- **The samples** are in `SampleList.cs`, each with its picture and its icon. From this list come `site/.lunet/data/samples.json`, `site/samples/menu.yml` and the readme of each package in `src/Demos/`. The summary of a sample is the `<Description>` of its package. `SampleIcons.cs` draws the icons for the programs, the packages and the website.
- **The files** are `site/img/shots/<name>-dark.webp` and `-light.webp`, with smaller ones such as `<name>-dark-800.webp`. `site/.lunet/data/shots.json` has their sizes, which the pages need. `colors.json` has the average color of each small block, by which the test finds an old picture.
- **A moving picture** begins with the still one: `Moves` says what happens then, and `Film.Pass` lets the time go on. Its file is `<name>-dark-moving.webp`. The page loads it only for a reader who has nothing against motion, with a button that stops it.
- **The guide** has its pictures in `Guide/GuideShots.cs`. Each names a page and the number of a code block, and the program runs this block, so the picture always shows the example above it. Take it again after a change of the example.
- **The same picture each time:** the clock, the culture and the data are fixed, and nothing comes from the computer that takes it. An app that chooses its own theme must be told the one of the shot.
- **The 3D scene** was drawn by a GPU before, because the computer that takes the pictures may have none. `Scene/` has it, and the controls around it are drawn as in each shot. After a change of `samples/Studio`, `XAUI_STUDIO=/tmp/studio dotnet test src/XenoAtom.UI.Sdl.Tests -c Release --filter TheStudio_IsDrawn` writes `…-site-dark.png` and `…-site-light.png`: save them as JPEG in `Scene/`.
