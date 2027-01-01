---
title: "UI 33: a professional look for the Files app"
status: in-progress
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
| A file is a page filled with a strong color | A sheet with the sign, and a band with the ending, in the color of the type |
| A film is a red page | A piece of film with a play sign |
| Filters are tinted pills with dots | Quiet keys with the sign of the type. A chosen one is azure |
| "New folder" and a wide "Open" are both azure | Only "Open" is. Copy, copy path and trash are signs beside it |

## Decisions

- **Color has three sources:** the content, the type of a file, and what the user has chosen. The same color marks a type in the filters, on the pages and in "What takes the room", always with its sign or its name.
- **Two directions were compared as pictures of the running app.** The other one kept the title, four small photos and the colors of the places, only muted. It needed 60 units more above the files, and still had five colors in the side bar.
- **The head no longer gets smaller while somebody scrolls.** Without the title there is nothing to take away, so nothing moves. In a window lower than 520 units it still leaves out what is in the folder.
- **A folder without a color of its own says so** (`Folder.Color` is `null`). The menu has "No color of its own" as the way back.
- **Nothing of the framework changed.** `Tab.Tint` and `Theme.GetTint` stay for apps that want them.

## Steps

- [x] Pictures of two directions, and the decision
- [x] All views in the three themes, narrow and wide, from right to left, and with texts of 200 %
- [x] A test of the contrast of the pages in five themes, and a picture of files without a photo
- [x] The pictures of the website that show Files: `files`, `hero-files`, `look` and the link preview
- [ ] The visual review and the code review
- [ ] Scrolling measured before and after
