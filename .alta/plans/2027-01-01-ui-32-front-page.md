---
title: "UI 32: the front page shows more"
status: in-progress
created: 2027-01-01
summary: The front page of the website gets a row of ten large screens from the sample apps and the Gallery, by mouse, touch, trackpad and keyboard. What said the same twice goes away. All pictures come from one command.
---

# UI 32: the front page shows more

The user wants the good screens of the Gallery on the front page, as a carousel or something better, with all pictures taken by a program.

## What is there

**What you can build** is a row of screens from one edge of the page to the other, right after the first window. The current one is in the middle and 960 px wide at most, and its neighbours look in from both sides.

| | How |
| :--- | :--- |
| Finger, trackpad | The browser scrolls the row and lets each screen stop in the middle |
| Mouse | Two buttons, the names below, or a click on a neighbour |
| Keyboard | Left, Right, Home and End on the row. The buttons and the names can be reached with Tab |
| Screen reader | A named region with a list. After a move it says "3 of 10" |
| Less motion | The row jumps. It never moves by itself |
| Phone | The screen has 88 % of the width, with the two buttons below. The names are not shown |
| No script | A row that scrolls, and the names are links to their screen |

**The screens:** 3D scenes, docking, trees, charts, windows, live data, dials and meters, tables, SVG, documents.

**To add one,** such as the spreadsheet of plan 30: one entry and one shot in `eng/site/Shots/ScreenShots.cs` (`site/AGENTS.md`, "The screens of the front page").

## Decisions

- **A row, and no wall or list.** Three sketches were made with real pictures. All screens at once are twice as high and too small to read. A list of names beside one picture looks like "One app, many looks" right below it.
- **"Complete apps" is gone.** Editor, System and Synthesizer are in the row, with links to their code.
- **Six cards of controls, not nine,** and none that the row shows already. The page is 1,390 px shorter on a wide screen.
- **No screen about progress bars.** As a window it was scattered. The progress bar has a card.
- **All windows of the row have one shape,** 1.5625 to 1. A test checks it. The window of a shot is as small as its content allows, so its texts can be read on the page.
- **Two files for each screen,** 1,000 and 1,920 px. With 800 and 1,500 px a normal display loaded the large one.
- **The scene of a narrow view is cut at its sides,** as an engine does it. It was stretched before.

## Numbers

Measured in Edge at 1440 x 900, with an empty cache.

| | Before | After |
| :--- | ---: | ---: |
| Pictures when the page opens | 317 KB | 298 KB |
| Everything when the page opens | 1,284 KB | 1,274 KB |
| After a scroll to the end | 2,702 KB | 2,495 KB |
| Height of the page | 9,742 px | 8,351 px |

## Steps

- [x] Look at all pages of the Gallery, and choose
- [x] Three sketches as real pages, wide and 390 px
- [x] The row, its shots and its data
- [x] The rest of the page: shorter, without doubles
- [x] The sample Editor at the start of the guide, and four screens in `readme.md`. The overview of the controls has a picture for each, and needs no other
- [ ] A visual review by neon, and a review of script, accessibility and shots by astra
- [ ] By a person: a finger on a real phone, a trackpad, and a screen reader
