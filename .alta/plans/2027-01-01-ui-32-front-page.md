---
title: "UI 32: the front page shows more"
status: done
created: 2027-01-01
summary: The front page of the website gets a row of large screens from the sample apps and the Gallery, by mouse, touch, trackpad and keyboard, and a part about speed right below it. What said the same twice goes away. All pictures come from one command.
---

# UI 32: the front page shows more

The user wants the good screens of the Gallery on the front page, as a carousel or something better, with all pictures taken by a program.

## What is there

**What you can build** is a row of screens from one edge of the page to the other, right after the first window. The current one is in the middle and 960 px wide at most, and its neighbours look in from both sides. On a low display it is smaller, so that the window, its text and the buttons are seen together.

| | How |
| :--- | :--- |
| Finger, trackpad | The browser scrolls the row and lets each screen stop in the middle |
| Mouse | Two buttons, the names below, or a click on a neighbour |
| Keyboard | Left, Right, Home and End on the row. The buttons and the names can be reached with Tab |
| Screen reader | A named region with a list. When the row rests after a move, it says "3 of 9: Trees" |
| Less motion | The row jumps. It never moves by itself |
| Phone | The screen has 84 % of the width, with the two buttons below. The names are not shown |
| No script | A row that scrolls, and the names are links to their screen |

**The screens:** 3D scenes, docking, trees, dials and meters, charts, floating windows, tables, live data, documents.

**To add one,** such as the spreadsheet of plan 30: one entry and one shot in `eng/site/Shots/ScreenShots.cs` (`site/AGENTS.md`, "The screens of the front page").

**Built for speed** follows the row: six large numbers with what each means for a person, four reasons, and links to the comparison and to the page Performance of the guide. The user asked for it on 2027-01-01.

| What it says | Where it comes from |
| :--- | :--- |
| 2.1 ms, 2.4 ms, 82 ms, 46 MiB, 16.6 MB | `doc/comparison.md` |
| 0 bytes while something moves | `AllocationTests`, `SteadyTests`, `ScrollTests`, `DataGridFrameTests`, `FadePictureTests` |
| Only what changed is updated | `LayoutTests.NothingChanges_NothingRuns`, and the tests of `XenoAtom.Reactive` |
| Lists make only the rows in sight | `ClockTests.OnlyTheRowsOfAListThatAreSeen_Run`, `ListReviewTests` |
| No frame while nothing changes | `FrameLogTests.QuietWindow_HasNoFrames`, `LostNewsTests` |

## Decisions

- **A row, and no wall or list.** Three sketches were made with real pictures. All screens at once are twice as high and too small to read. A list of names beside one picture looks like "One app, many looks" right below it.
- **"Complete apps" is gone.** Editor, System and Synthesizer are in the row, with links to their code.
- **Six cards of controls, not nine,** and none that the row shows already. The page is 1,390 px shorter on a wide screen.
- **No screen about progress bars or SVG.** The first was scattered as a window. The second had eight white sheets on a dark window. Both have their page in the guide.
- **All windows of the row have one shape,** 1.5625 to 1. A test checks it. The window of a shot is as small as its content allows, so its texts can be read on the page.
- **Two files for each screen,** 1,000 and 1,920 px. With 800 and 1,500 px a normal display loaded the large one.
- **The scene of a narrow view is cut at its sides,** as an engine does it. It was stretched before.

## Numbers

Measured in Edge at 1440 x 900, with an empty cache.

| | Before | After |
| :--- | ---: | ---: |
| Pictures when the page opens | 317 KB | 337 KB |
| Everything when the page opens | 1,284 KB | 1,316 KB |
| After a scroll to the end | 2,702 KB | 2,532 KB |
| Height of the page | 9,741 px | 8,693 px |
| On a phone, everything when the page opens | 1,250 KB | 1,344 KB |

The page opens with 32 KB more, and with 94 KB more on a phone. The browser loads pictures before they are in sight, and the first three of the row are near enough. They come late, so the first window does not wait for them.

## The reviews

**Astra** (script, accessibility, shots) found nine things, all right and all repaired: a link that Tab reached outside of the page, a menu that covered the screen without a script, a resize that lost the screen, a status that spoke too early, links that only their color showed, a name that two regions had, wrong sizes for the browser, names that were not escaped, and tests that let wrong screens pass.

**Neon** (pictures at six widths) found 22. Repaired: the synthesizer over the text at 768 px, the code that was cut below 1,100 px, a row that was higher than the display, the texts of the neighbours, names in two lines, the button that cannot be pressed, distances between sections, the order, texts that said the same twice, a table without a filter, an article without its code and chart, and the icons in seven colors on the page of windows. Not taken:

- The shadow of the first window goes on into the next section. That is how a shadow looks.
- Windows that cover each other on the desk: this is what the picture is about.
- Live data stays, also with the film of the agent further down: one shows curves, the other a list.
- The gap in the chart shows that no values came in this time.
- Cards in two columns on a phone: their texts could not be read.
- The Editor keeps its size and its name. Smaller, it has no room for three panes.
- Other places of the windows at the top of the page on tablets and phones.

## Steps

- [x] Look at all pages of the Gallery, and choose
- [x] Three sketches as real pages, wide and 390 px
- [x] The row, its shots and its data
- [x] The rest of the page: shorter, without doubles
- [x] The sample Editor at the start of the guide, and four screens in `readme.md`. The overview of the controls has a picture for each, and needs no other
- [x] A visual review by neon, and a review of script, accessibility and shots by astra
- [x] A part about speed below the row
- [ ] By a person: a finger on a real phone, a trackpad, a screen reader, Safari and Firefox
