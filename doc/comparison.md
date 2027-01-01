# Comparison with other frameworks

The same small app, written three times: with XenoAtom.UI, with [Avalonia](https://avaloniaui.net) and with [Uno Platform](https://platform.uno). This page says how long each one takes, how much memory it needs, and where XenoAtom.UI is worse.

The authors of XenoAtom.UI wrote all three apps and chose what is measured. The code is in [`comparison/`](../comparison/), so you can look for mistakes and measure again. If one of the other apps can be written better, tell us.

## In short

Measured on 2026-12-31 on Linux, in the middle of 5 rounds, drawn by the processor:

| | XenoAtom.UI | Avalonia | Uno |
| :--- | ---: | ---: | ---: |
| From the start to the first picture | 82 ms | 68 ms | 222 ms |
| Memory after the first picture | 44 MiB | 66 MiB | 114 MiB |
| Memory after use | 46 MiB | 78 MiB | 129 MiB |
| All files on the disk | 16.6 MB | 35.6 MB | 79.4 MB |
| A step of the wheel in 100,000 rows | 2.1 ms | 23 ms | no answer |
| A letter in a field | 1.8 ms | 17 ms | 24 ms |
| A letter in a text of 5,000 lines | 2.4 ms | 107 ms | 207 ms |
| Another size of the window | 8.6 ms | 28 ms | 40 ms |

**Where XenoAtom.UI is worse:**

- **The first picture comes later than the one of Avalonia:** 82 ms, and Avalonia 68 ms. The starts of Avalonia fall into two groups, about 17 ms apart, which fits its clock of 60 pictures a second. Here 14 of 15 were in the early group. In the measurement before this one, with an older version of XenoAtom.UI, there were 5 of 15, and the two apps were 4 ms apart.
- **With Vulkan by software it starts more slowly:** 279 ms, and Avalonia 116 ms. The very first start takes 2.0 seconds, and Avalonia 0.23: the processor has to compile the shaders then. In a trial with XenoAtom.Drawing 0.7.0 the one for shadows alone took about three quarters of the time. An app only meets this with `Desktop.Vulkan`: `Desktop.Default` draws without Vulkan when there is no GPU. [A real GPU](development.md#metal-and-the-drivers-of-macos) of an Apple M4 Pro took 104 ms for the first start of another small app.
- **With Vulkan by software it needs more memory for a small window:** 241 MiB, and Avalonia 170 MiB.
- **What this page does not measure:** the others have more controls, more systems, such as phones and the web, more tools, and years of use in real apps. XenoAtom.UI has no release yet.

## What is compared

A window of 1000 x 700 with a field, two buttons, a check box, a list with 100,000 rows of four columns, a text with several lines, and a status line. [Sample.cs](../comparison/Shared/Sample.cs) makes the same data for all.

| | Version | Code |
| :--- | :--- | :--- |
| XenoAtom.UI | commit `394f115f`, XenoAtom.Drawing 0.8.0, XenoAtom.Reactive 0.8.1 | [Program.cs](../comparison/XenoAtom/Program.cs) |
| Avalonia | 12.2.2, with its Fluent theme | [MainWindow.axaml](../comparison/Avalonia/MainWindow.axaml) |
| Uno Platform | Uno.Sdk 7.0.22, Uno.WinUI 7.0.65, drawn with Skia | [MainPage.xaml](../comparison/Uno/MainPage.xaml) |

Uno is the third one because it runs on Linux, macOS and Windows, can be published with NativeAOT, and has a free license (Apache 2.0). It also has another origin than Avalonia: the API of WinUI.

- **Each app is written as the docs of its framework say:** its own list, which only makes the rows that are seen, compiled bindings, Release, trimming and NativeAOT.
- **All are drawn in the same way:** by the processor in the first table, and with Vulkan in the second one.
- **All ran on the same computer:** a container with Ubuntu 26.04 and 4 cores on a Mac with an Apple M4 Pro, .NET 11.0.100, Mesa 26.2.4. The X server has no screen (Xvfb), and there is a window manager (openbox) but no compositor.

## How it is measured

[A program](../comparison/Measure/) looks at each app from outside. It sends keys, the wheel and new sizes through the X server, and hears from it when pixels change. Then it reads these pixels, and only counts a change that belongs to the action.

- **A time** goes from the action to the first right picture on the screen of the X server. No app is asked for its own numbers.
- **The apps take turns,** and each round begins with another one.
- **A cell** has the median, and in brackets the range of the middle 80 %.
- **The computer was quiet:** no build and no test ran. The load is [written down](../comparison/results/load.txt) every two minutes.

Measure again with Docker, from the folder of the repository:

```sh
comparison/measure.sh --rounds 5
comparison/measure.sh --rounds 3 --gpu
```

The first one takes about 20 minutes after the build, and the second one 12. The numbers go to `comparison/results/`, where [those of this page](../comparison/results/numbers.csv) are, too.

## Drawn by the processor

5 rounds with 3 starts in each.

| | XenoAtom.UI | Avalonia | Uno |
| :--- | ---: | ---: | ---: |
| first picture, ms | 81.66 (69.28 to 83.92) | 67.64 (63.68 to 69.91) | 221.84 (204.87 to 234.59) |
| memory after the first picture: resident, MiB | 43.9 (43.85 to 43.91) | 65.89 (65.87 to 67.52) | 114.45 (114.29 to 114.6) |
| at rest: processor, ms in a second | 0.13 (0.11 to 0.14) | 0.24 (0.22 to 0.25) | 5.22 (4.46 to 5.68) |
| at rest: threads that wake up, in a second | 1 (1 to 1) | 1 (1 to 1) | 35.7 (34.42 to 37.16) |
| at rest: changes of the screen, in a second | 0.1 (0.1 to 0.1) | 0.1 (0.1 to 0.1) | 11 (10.82 to 13.24) |
| one step of the wheel, ms | 2.12 (1.7 to 2.49) | 22.92 (13.21 to 31.74) | not seen |
| one step of the wheel: processor for each, ms | 4.6 (4.4 to 4.67) | 21.44 (20.41 to 22.62) | – |
| one row further, with a key, ms | 3.2 (2.21 to 3.74) | 24.05 (14.72 to 37) | 26.83 (22.74 to 29.36) |
| one row further, with a key: processor for each, ms | 4.64 (4.49 to 4.83) | 23.33 (23.26 to 24.27) | 12.8 (12.37 to 15.6) |
| one page further, ms | 4.17 (3.31 to 4.84) | 23.75 (14.94 to 35.89) | not seen |
| one page further: processor for each, ms | 5.35 (5.24 to 5.52) | 23.5 (22.78 to 23.91) | – |
| to the last row, and back, ms | 5.13 (3.64 to 6.01) | 25.27 (17.03 to 39.89) | not seen |
| to the last row, and back: processor for each, ms | 6.14 (5.82 to 6.44) | 25.44 (23.98 to 26.97) | – |
| a letter in a field, ms | 1.76 (1.28 to 2.07) | 17.32 (7.59 to 26.57) | 23.99 (3.46 to 28.37) |
| a letter in a field: processor for each, ms | 1.68 (1.59 to 1.76) | 12.14 (11.85 to 12.61) | 9.31 (8.97 to 9.8) |
| at rest, with a caret: processor, ms in a second | 3.25 (3.17 to 3.28) | 23.47 (22.59 to 25.53) | 18.82 (17.61 to 19.05) |
| at rest, with a caret: threads that wake up, in a second | 17.2 (11.3 to 17.36) | 55.2 (54.4 to 56.48) | 83 (80.06 to 87.72) |
| at rest, with a caret: changes of the screen, in a second | 2 (2 to 2) | 20.1 (19.3 to 20.68) | 42.6 (41.3 to 43.12) |
| a letter in a text of 20 lines, ms | 2.16 (1.63 to 2.64) | 20.94 (10.73 to 29.26) | 27.01 (6.14 to 31.75) |
| a letter in a text of 20 lines: processor for each, ms | 2.1 (2 to 2.13) | 14.25 (14.12 to 15.04) | 10.78 (10.38 to 11.07) |
| another size of the window: complete, ms | 8.58 (6.47 to 11.58) | 28.42 (18.06 to 37.72) | 40.4 (28.28 to 336.26) |
| another size of the window: processor for each, ms | 7.59 (7.49 to 7.94) | 13.68 (13.22 to 15.07) | 24.19 (23.51 to 26.54) |
| memory after use: resident, MiB | 45.69 (45.6 to 45.71) | 78.03 (76.43 to 78.11) | 129.42 (127.8 to 130.72) |
| first picture, 5,000 lines, ms | 82.29 (76.28 to 84.02) | 148.51 (146.17 to 158.17) | 386.28 (385.02 to 413.61) |
| a letter in a text of 5,000 lines, ms | 2.36 (1.86 to 2.82) | 106.68 (96.7 to 119.95) | 207.29 (157.04 to 219.49) |
| a letter in a text of 5,000 lines: processor for each, ms | 2.22 (2.17 to 2.42) | 111.73 (111.03 to 112.85) | 210.2 (207.22 to 215.79) |
| memory with 5,000 lines: resident, MiB | 46.13 (46.13 to 46.15) | 162.85 (156.14 to 171.04) | 392.38 (372.44 to 450.88) |

## Drawn with Vulkan by software

There was no GPU here. Mesa played one with the processor, for all three apps. So these numbers say **nothing about a real GPU**. They show that the order stays the same for most actions, and what the start costs. 3 rounds with 3 starts in each.

The first round began without a cache for the programs of the GPU. This is why some ranges of XenoAtom.UI go far up: its first two starts took 1981 and 1345 ms, and it still worked while it should have been at rest.

| | XenoAtom.UI | Avalonia | Uno |
| :--- | ---: | ---: | ---: |
| first picture, ms | 278.82 (275.36 to 1472.18) | 115.8 (109.12 to 144.84) | 262.67 (258.73 to 369.8) |
| memory after the first picture: resident, MiB | 240.82 (240.75 to 240.84) | 169.74 (169.54 to 171.97) | 236.06 (236.01 to 244.18) |
| at rest: processor, ms in a second | 0.14 (0.12 to 31.06) | 0.24 (0.23 to 0.25) | 15.28 (14.27 to 15.7) |
| at rest: threads that wake up, in a second | 1 (1 to 20.92) | 1 (1 to 1) | 66.1 (64.34 to 67.06) |
| at rest: changes of the screen, in a second | 0.1 (0.1 to 0.26) | 0.1 (0.1 to 0.1) | 1.3 (1.3 to 1.3) |
| one step of the wheel, ms | 7.82 (6.55 to 8.96) | 25.71 (16.74 to 33.99) | not seen |
| one step of the wheel: processor for each, ms | 29.5 (28.97 to 29.63) | 47.69 (47.44 to 47.72) | – |
| one row further, with a key, ms | 8.42 (6.98 to 9.49) | 27.88 (20.54 to 39.54) | 30.99 (26.2 to 33.57) |
| one row further, with a key: processor for each, ms | 31.07 (28.47 to 31.72) | 46.68 (45.88 to 47.84) | 31.16 (30.45 to 32.09) |
| one page further, ms | 8.25 (6.72 to 10.28) | 27.66 (20.52 to 38.06) | not seen |
| one page further: processor for each, ms | 27.55 (27.28 to 27.61) | 41.24 (40.94 to 41.41) | – |
| to the last row, and back, ms | 9.13 (7.81 to 12.26) | 28 (20.52 to 43.6) | not seen |
| to the last row, and back: processor for each, ms | 26.32 (25.96 to 26.5) | 46.81 (43.72 to 49.37) | – |
| a letter in a field, ms | 6.25 (4.79 to 7.09) | 25.28 (13.52 to 33.64) | 30.5 (9.05 to 33.76) |
| a letter in a field: processor for each, ms | 6.12 (5.98 to 6.15) | 28.58 (28.27 to 28.68) | 28.98 (28.24 to 30.29) |
| at rest, with a caret: processor, ms in a second | 11.18 (11.03 to 11.24) | 53.24 (52.65 to 53.48) | 62.39 (60.08 to 63.94) |
| at rest, with a caret: threads that wake up, in a second | 54 (53.84 to 54.8) | 128 (127.12 to 128.8) | 202.4 (201.2 to 203.04) |
| at rest, with a caret: changes of the screen, in a second | 2 (2 to 2) | 1.9 (1.9 to 1.98) | 4.1 (3.94 to 4.1) |
| a letter in a text of 20 lines, ms | 6.33 (5.57 to 7.36) | 24.84 (15.97 to 34.14) | 33.02 (11.41 to 36.05) |
| a letter in a text of 20 lines: processor for each, ms | 7.36 (7.16 to 7.47) | 32.36 (32.05 to 32.41) | 34.63 (32.32 to 35.22) |
| another size of the window: complete, ms | 14.48 (11.18 to 19.89) | 33.09 (21.15 to 42.38) | 321.25 (44.39 to 431.46) |
| another size of the window: processor for each, ms | 29.67 (28.49 to 31.33) | 46.03 (43.12 to 46.39) | 82.31 (82.28 to 88.08) |
| memory after use: resident, MiB | 253.09 (252.99 to 303.68) | 192.58 (192.36 to 197.13) | 267.97 (266.3 to 272.19) |
| first picture, 5,000 lines, ms | 282.01 (280.9 to 282.62) | 199.69 (180.34 to 199.79) | 433.04 (426.31 to 464.99) |
| a letter in a text of 5,000 lines, ms | 6.83 (5.92 to 10.82) | 111.44 (101.86 to 122.45) | 214.11 (172.72 to 233.69) |
| a letter in a text of 5,000 lines: processor for each, ms | 9.62 (9.32 to 9.75) | 123.61 (122.48 to 123.65) | 232.44 (231.39 to 233.12) |
| memory with 5,000 lines: resident, MiB | 249.91 (249.84 to 251.56) | 280.03 (272.34 to 282.67) | 549.48 (524.16 to 557.9) |

**The very first start** has no cache with the programs of the GPU yet. A new version of the driver throws the cache away, too. The middle of 3 starts each, with an empty home folder:

| | XenoAtom.UI | Avalonia | Uno |
| :--- | ---: | ---: | ---: |
| First start, ms | 2016 | 233 | 604 |
| Second start, ms | 258 | 98 | 241 |

## Size on the disk

What a user gets, without symbols:

| App | Program | All files | As .tar.gz |
| :--- | ---: | ---: | ---: |
| XenoAtom.UI | 9.9 MB | 16.6 MB | 7.8 MB |
| Avalonia | 22.2 MB | 35.6 MB | 14.5 MB |
| Uno | 58.0 MB | 79.4 MB | 31.3 MB |

## What is not the same

- **The clock of the screen.** Avalonia draws in step with a clock of 60 pictures a second. XenoAtom.UI draws at once after an action. This is a large part of the difference between 2 and 23 ms. On a display with 60 Hz each picture waits for the display, so that part disappears. The row "processor for each" does not depend on it.
- **"Processor for each"** also has the 100 ms after each action in which the program waits for more changes.
- **Uno does not take the wheel, Page Down and End** in this setup, so these cells are empty. A row further with a key works. We do not know whether this is the X server, our app or Uno.
- **The rows** are 32 pixels high in all three. XenoAtom.UI and Avalonia know this before they make a row. The list of Uno only takes a least height.
- **The looks** are those that each framework brings. They have different fonts, round corners and margins.
- **The caret.** Drawn by the processor, the others change the screen 20 and 43 times a second while a field has the keyboard, and XenoAtom.UI twice. A caret that fades needs this, one that only blinks does not.
- **Large pages of memory are off.** The C library of this Ubuntu asks for pages of 2 MB, and whether it gets them depends on what else has run. The apps then have 14 to 22 MiB more. `GLIBC_TUNABLES=glibc.malloc.hugetlb=0` turns this off for all three.
- **Runtime async:** the app with XenoAtom.UI uses the async methods of the .NET 11 runtime, as its samples do. The others are built with the defaults of .NET.

## What nobody has measured yet

A real GPU, a real display, macOS and Windows. On Linux with a GPU and a session of X11, not Wayland, the program runs without Docker. [The Dockerfile](../comparison/Dockerfile) says what it needs. It moves the pointer and presses keys, so leave the computer alone meanwhile:

```sh
comparison/publish.sh "$PWD" ~/compare
dotnet ~/compare/Measure/Measure.dll ~/compare ~/compare/numbers.csv --rounds 5 --gpu
```
