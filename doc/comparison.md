# Comparison with other frameworks

The same small app, written three times: with XenoAtom.UI, with [Avalonia](https://avaloniaui.net) and with [Uno Platform](https://platform.uno). This page says how long each one takes, how much memory it needs, and where XenoAtom.UI is worse.

The authors of XenoAtom.UI wrote all three apps and chose what is measured. The code is in [`comparison/`](../comparison/), so you can look for mistakes and measure again. If one of the other apps can be written better, tell us.

## In short

Measured on 2026-12-31 on Linux, in the middle of 5 rounds, drawn by the processor:

| | XenoAtom.UI | Avalonia | Uno |
| :--- | ---: | ---: | ---: |
| From the start to the first picture | 80 ms | 84 ms | 215 ms |
| Memory after the first picture | 44 MiB | 66 MiB | 114 MiB |
| Memory after use | 46 MiB | 78 MiB | 128 MiB |
| All files on the disk | 16.6 MB | 35.6 MB | 79.4 MB |
| A step of the wheel in 100,000 rows | 2.0 ms | 22 ms | no answer |
| A letter in a field | 1.7 ms | 19 ms | 23 ms |
| A letter in a text of 5,000 lines | 2.3 ms | 108 ms | 202 ms |
| Another size of the window | 8.6 ms | 27 ms | 40 ms |

**Where XenoAtom.UI is worse:**

- **With Vulkan by software it starts more slowly:** 278 ms, and Avalonia 114 ms. The very first start takes 2.1 seconds, and Avalonia 0.26: the processor has to compile the shaders then, and the one for shadows alone takes about three quarters of the time. An app only meets this with `Desktop.Vulkan`: `Desktop.Default` draws without Vulkan when there is no GPU. [A real GPU](development.md#the-driver-of-macos) of an Apple M4 Pro took 104 ms for the first start of another small app.
- **With Vulkan by software it needs more memory for a small window:** 239 MiB, and Avalonia 167 MiB.
- **The first picture with the processor is no faster** than the one of Avalonia. The difference is smaller than the one between two starts.
- **What this page does not measure:** the others have more controls, more systems, such as phones and the web, more tools, and years of use in real apps. XenoAtom.UI has no release yet.

## What is compared

A window of 1000 x 700 with a field, two buttons, a check box, a list with 100,000 rows of four columns, a text with several lines, and a status line. [Sample.cs](../comparison/Shared/Sample.cs) makes the same data for all.

| | Version | Code |
| :--- | :--- | :--- |
| XenoAtom.UI | commit `9cc4c881`, XenoAtom.Drawing 0.7.0, XenoAtom.Reactive 0.8.1 | [Program.cs](../comparison/XenoAtom/Program.cs) |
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
| first picture, ms | 80.27 (66.54 to 84.22) | 84.49 (67.48 to 87.74) | 215.26 (198.71 to 225.88) |
| memory after the first picture: resident, MiB | 43.74 (43.73 to 43.75) | 65.82 (65.8 to 67.41) | 114.29 (114.15 to 114.47) |
| at rest: processor, ms in a second | 0.12 (0.11 to 0.13) | 0.23 (0.19 to 0.24) | 5.26 (4.98 to 5.93) |
| at rest: threads that wake up, in a second | 1 (1 to 1.12) | 1 (1 to 1) | 36.4 (35.18 to 38.58) |
| at rest: changes of the screen, in a second | 0.1 (0.1 to 0.1) | 0.1 (0.1 to 0.1) | 11.1 (10.56 to 12.12) |
| one step of the wheel, ms | 2.02 (1.7 to 2.39) | 22.21 (11.78 to 30.72) | not seen |
| one step of the wheel: processor for each, ms | 4.35 (4.24 to 4.54) | 22.03 (21.29 to 22.41) | – |
| one row further, with a key, ms | 3.04 (2.31 to 3.65) | 24.21 (14.88 to 34.77) | 26.71 (22.58 to 29.57) |
| one row further, with a key: processor for each, ms | 4.45 (4.42 to 4.67) | 25.15 (23.31 to 25.46) | 14.77 (12.48 to 15.62) |
| one page further, ms | 4.04 (3.11 to 4.73) | 24.75 (15.65 to 36.22) | not seen |
| one page further: processor for each, ms | 5.35 (5.26 to 5.45) | 23.16 (22.87 to 23.79) | – |
| to the last row, and back, ms | 4.9 (4.07 to 6) | 25.95 (16.16 to 37.25) | not seen |
| to the last row, and back: processor for each, ms | 6.12 (5.94 to 6.28) | 25.66 (24.65 to 26.85) | – |
| a letter in a field, ms | 1.74 (1.37 to 2.05) | 19.01 (8.19 to 27.45) | 22.97 (4.48 to 27.74) |
| a letter in a field: processor for each, ms | 1.65 (1.62 to 1.68) | 12.39 (12.27 to 12.73) | 8.51 (8.2 to 9.87) |
| at rest, with a caret: processor, ms in a second | 3.37 (3.1 to 3.54) | 24.81 (24.45 to 25.02) | 18.75 (18.37 to 19) |
| at rest, with a caret: threads that wake up, in a second | 11.5 (9.7 to 16.6) | 55.7 (54.92 to 57.48) | 84.9 (83.38 to 87.28) |
| at rest, with a caret: changes of the screen, in a second | 2 (2 to 2) | 19.6 (19.42 to 21.16) | 42.5 (41.34 to 43.26) |
| a letter in a text of 20 lines, ms | 2.16 (1.71 to 2.62) | 20.49 (10.65 to 29.46) | 25.73 (6.41 to 31.28) |
| a letter in a text of 20 lines: processor for each, ms | 2.1 (2.02 to 2.2) | 14.65 (14.24 to 15.12) | 10.42 (10.29 to 11.14) |
| another size of the window: complete, ms | 8.58 (6.67 to 10.52) | 27.36 (22.56 to 38.08) | 40.21 (30.74 to 328.81) |
| another size of the window: processor for each, ms | 7.49 (7.17 to 7.7) | 14.6 (13.16 to 15.69) | 25.49 (24.24 to 26.03) |
| memory after use: resident, MiB | 45.51 (45.5 to 45.54) | 77.92 (76.24 to 78.03) | 128.46 (127.64 to 129.26) |
| first picture, 5,000 lines, ms | 84.5 (83.77 to 85.74) | 152.12 (148.29 to 158.72) | 391.38 (381.99 to 402.97) |
| a letter in a text of 5,000 lines, ms | 2.33 (2.01 to 2.79) | 107.81 (98.03 to 119.55) | 202.45 (157.55 to 227.14) |
| a letter in a text of 5,000 lines: processor for each, ms | 2.32 (2.18 to 2.35) | 112.16 (111.6 to 113.01) | 214.4 (210.39 to 216.29) |
| memory with 5,000 lines: resident, MiB | 45.95 (45.93 to 45.96) | 169.3 (159.59 to 172.41) | 397.04 (380.24 to 435.74) |

## Drawn with Vulkan by software

There was no GPU here. Mesa played one with the processor, for all three apps. So these numbers say **nothing about a real GPU**. They show that the order stays the same for most actions, and what the start costs. 3 rounds with 3 starts in each.

| | XenoAtom.UI | Avalonia | Uno |
| :--- | ---: | ---: | ---: |
| first picture, ms | 278.02 (272.8 to 284.24) | 113.73 (108.85 to 124.83) | 265.03 (259.13 to 272.3) |
| memory after the first picture: resident, MiB | 238.57 (238.54 to 238.59) | 167.38 (167.36 to 167.42) | 233.53 (233.35 to 233.76) |
| at rest: processor, ms in a second | 0.11 (0.11 to 0.11) | 0.21 (0.2 to 0.22) | 14.69 (12.9 to 15.67) |
| at rest: threads that wake up, in a second | 1 (1 to 1) | 1 (1 to 1) | 65.3 (64.9 to 66.66) |
| at rest: changes of the screen, in a second | 0.1 (0.1 to 0.1) | 0.1 (0.1 to 0.1) | 1.3 (1.3 to 1.3) |
| one step of the wheel, ms | 7.34 (5.3 to 8.9) | 26.85 (15.66 to 34.04) | not seen |
| one step of the wheel: processor for each, ms | 29.57 (29.48 to 30.59) | 48.57 (47.54 to 48.6) | – |
| one row further, with a key, ms | 8.02 (6.89 to 9.59) | 27.14 (20.91 to 37.37) | 31.58 (26.08 to 33.66) |
| one row further, with a key: processor for each, ms | 29.08 (28.98 to 31.17) | 45.48 (44.59 to 45.7) | 31.84 (31.65 to 34.09) |
| one page further, ms | 8.25 (6.66 to 10.19) | 26.49 (18.79 to 40.45) | not seen |
| one page further: processor for each, ms | 28.03 (27.69 to 30.02) | 41.14 (40.02 to 41.45) | – |
| to the last row, and back, ms | 8.81 (7.71 to 10.29) | 28.47 (20.16 to 39.41) | not seen |
| to the last row, and back: processor for each, ms | 28.32 (28.02 to 28.45) | 45.7 (44.85 to 46.17) | – |
| a letter in a field, ms | 6.18 (5.6 to 7.02) | 24.82 (14.09 to 32.91) | 30.86 (11.41 to 33.55) |
| a letter in a field: processor for each, ms | 6.12 (5.99 to 6.29) | 29.99 (27.78 to 30.37) | 31.69 (31.52 to 32.03) |
| at rest, with a caret: processor, ms in a second | 11.06 (10.11 to 11.6) | 54.03 (52.34 to 56.28) | 59.74 (59.52 to 60.42) |
| at rest, with a caret: threads that wake up, in a second | 55.6 (55.12 to 56.4) | 124.3 (122.86 to 125.02) | 186.7 (185.98 to 192.62) |
| at rest, with a caret: changes of the screen, in a second | 2 (2 to 2) | 1.9 (1.9 to 1.9) | 3.9 (3.82 to 3.9) |
| a letter in a text of 20 lines, ms | 6.27 (3.98 to 7.22) | 28.11 (18.1 to 35.13) | 33.11 (12.84 to 35.62) |
| a letter in a text of 20 lines: processor for each, ms | 7 (6.61 to 7.58) | 32.71 (32.67 to 33.09) | 34.86 (33.61 to 35.1) |
| another size of the window: complete, ms | 13.98 (10.32 to 18.65) | 31.76 (18.01 to 43.21) | 57.21 (46.03 to 429.18) |
| another size of the window: processor for each, ms | 30.84 (25.9 to 31.43) | 44.83 (42.54 to 46.6) | 79.25 (72.78 to 84.23) |
| memory after use: resident, MiB | 250.75 (250.72 to 250.78) | 191.64 (190.03 to 193.81) | 261.96 (261.29 to 263.33) |
| first picture, 5,000 lines, ms | 287.78 (285.53 to 290.71) | 195.49 (192.29 to 207.67) | 455.88 (455.13 to 465.55) |
| a letter in a text of 5,000 lines, ms | 6.09 (4.23 to 10.95) | 111.26 (99.26 to 123.39) | 216.85 (175.32 to 232.72) |
| a letter in a text of 5,000 lines: processor for each, ms | 9.69 (8.73 to 9.78) | 123.14 (120.51 to 123.77) | 238.06 (228.43 to 239.42) |
| memory with 5,000 lines: resident, MiB | 247.7 (247.65 to 247.74) | 278.12 (277.23 to 278.12) | 550.16 (541.13 to 564.64) |

**The very first start** has no cache with the programs of the GPU yet. A new version of the driver throws the cache away, too. The middle of 3 starts each, with an empty home folder:

| | XenoAtom.UI | Avalonia | Uno |
| :--- | ---: | ---: | ---: |
| First start, ms | 2057 | 256 | 627 |
| Second start, ms | 262 | 99 | 247 |

## Size on the disk

What a user gets, without symbols:

| App | Program | All files | As .tar.gz |
| :--- | ---: | ---: | ---: |
| XenoAtom.UI | 9.8 MB | 16.6 MB | 7.7 MB |
| Avalonia | 22.2 MB | 35.6 MB | 14.5 MB |
| Uno | 58.0 MB | 79.4 MB | 31.3 MB |

## What is not the same

- **The clock of the screen.** Avalonia draws in step with a clock of 60 pictures a second. XenoAtom.UI draws at once after an action. This is a large part of the difference between 2 and 22 ms. On a display with 60 Hz each picture waits for the display, so that part disappears. The row "processor for each" does not depend on it.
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
