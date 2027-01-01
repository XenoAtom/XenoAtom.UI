---
title: "UI 33: a professional look for the Files app"
status: done
created: 2027-01-01
summary: Files gets a calm surface. Color comes from the photos, from the type of a file and from what the user has chosen, and no longer from each place, tab, head and filter at once.
---

# UI 33: a professional look for the Files app

Read [the overview](2026-12-29-ui-00-overview.md) first. [UI 15](2026-12-29-ui-15-files.md) built the app.

The owner on 2027-01-01: "the file app is a bit to cheap, maybe does not look enough professional with all its colors. I asked for colors previously, and we should still have some, but try to make it more pro".

## What made it look cheap

| Before | Now |
| :--- | :--- |
| Each place has a filled chip in another strong color | A line icon in the color of the text. The open place is azure |
| The head has a tinted ground, a large title and slanted photos | No ground and no title, because the tab and the path have the name. What is in the folder stands beside the path |
| A folder has the color of its place, so Pictures is violet all over | One quiet blue that is mixed from the accent and the plate of the theme. Another color only when the user has given one |
| A file is a page filled with a strong color | A sheet with the sign, and a band with the ending, in the color of the type. In a list the band is slim and has no letters |
| A film is a red page | A piece of film with a play sign |
| Filters are tinted pills with dots | Quiet keys with the sign of the type and a small number. A chosen one is azure |
| "New folder" and a wide "Open" are both azure | Only "Open" is. Copy stands beside it, and the trash is red and apart at the other end |

## Decisions

- **Color has three sources:** the content, the type of a file, and what the user has chosen. The same color marks a type in the filters, on the pages and in "What takes the room", always with its sign or its name.
- **Two directions were compared as pictures of the running app.** The other one kept the title, four small photos and the colors of the places, only muted. It needed 60 units more above the files, and still had five colors in the side bar.
- **The head no longer gets smaller while somebody scrolls.** Without the title there is nothing to take away, so nothing moves. In a pane lower than 520 units a narrow head still leaves out the line with what is in the folder, and below 360 units the filters are among the options, as in a narrow pane.
- **A folder without a color of its own says so** (`Folder.Color` is `null`). The menu has "No color of its own" as the way back.
- **Nothing of the framework changed.** `Tab.Tint` and `Theme.GetTint` stay for apps that want them.

## The reviews

Two reviewers looked at the first version, one at the pictures and one at the code.

- **Taken:** the filters leave a low pane, where they took all the room of the files; a folder that becomes a link gets its sign; a search shows the colors that folders have; the open folder is found without an allocation; `.env` has no ending; a calmer film in light themes; the sheet has its outline around the band; the trash is red and apart; "No color of its own" among the colors of the options; the meter of a disk is nearer to its name; lines between a head and the files, and below a preview without a photo.
- **Not taken:** folders in one blue in all themes. They follow the accent, because one line of code then changes the whole app, and the sign in the filter now has the same color as the folders. Filters that leave all files stay, because the head would change its height while somebody types a search. The filters keep their round corners with the skin `DraftSkin`: they are a control of the app, which does not know that skin.

## Scrolling before and after

5,500 files and folders of eight types in a window of 1500 x 900, each step 137 units, 1,500 steps, three runs in turns on the same busy Mac. The middle one of the medians:

| | Before | Now |
| :--- | ---: | ---: |
| List, one frame without the pixels | 128 µs | 128 µs |
| Tiles, one frame without the pixels | 152 µs | 149 µs |
| List, the picture by the CPU | 6.4 ms | 5.9 ms |
| Tiles, the picture by the CPU | 8.2 ms | 6.9 ms |

The differences of the pictures are as large as those between two runs, so nothing got slower, and no gain is claimed. A scroll allocates nothing, as before (`AScroll_AllocatesNothing`).

## Steps

- [x] Pictures of two directions, and the decision
- [x] All views in the three themes, narrow and wide, from right to left, and with texts of 200 %
- [x] A test of the contrast of the pages in five themes, and a picture of files without a photo
- [x] The pictures of the website that show Files: `files`, `hero-files`, `look` and the link preview
- [x] The visual review and the code review
- [x] Scrolling measured before and after
- [x] Files in a real window on Linux, with Vulkan and with the CPU by software: open a place, scroll, select a file. The checks of `XenoAtom.UI.Sdl.Checks` with X11, with the CPU and with Wayland
- [ ] For a person: the look on a real screen, on Windows and on a Mac. Nobody has looked at it there yet
