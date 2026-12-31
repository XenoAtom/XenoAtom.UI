---
title: "UI 24: drag and drop that can be felt"
status: in-progress
created: 2026-12-31
summary: Each app shows where something can be dropped, makes room for it and lets it land, without a line of code. A new control is a place to drop files and other things.
---

# UI 24: drag and drop that can be felt

Read [the overview](2026-12-29-ui-00-overview.md), [plan 19](2026-12-31-ui-19-motion-by-default.md) and `doc/drag-and-drop.md` first.

The owner on 2026-12-31: "In the gallery, when drag and dropping, we don't feel a visual feedback about the dropping target, which is very disturbing. I think that we should have more visual feedbac (At least the right part). But the left part is also a bit dull. We should make it more end-user friendly for a target (e.g. drop files or whatever with an icon). The drop target on the left should also give elements to drop into it, not just asking for opening an explorer."

## 1. What a person sees

| When | What |
| :--- | :--- |
| A drag begins | The row leaves its place: it is faded. What is dragged is in the hand. Each target that would take it has a quiet dashed edge |
| Over a target | A tint of the accent and an edge on the whole target, in the same frame |
| Between rows | The rows make room, and a slot in the accent shows where it lands. In its own list the row itself goes into the slot |
| A target refuses | A dashed edge in the color of a fault, a sign at the pointer, and the reason when the target has one |
| The drop | The picture flies to its new place, and the row there is marked for a moment |
| Escape, or a drop on nothing | The picture flies back, and the rows close up |

What the hand holds never glides. What makes room or lands takes `Motions.Room`.

## 2. Decisions

- **The edges lie over the window, in the one overlay of the drag, and the tint lies behind the content.** The target draws its tint after its own face and before its first child, so covers and pictures keep their colors. The edge carries the message, and in a dark theme the tint is about a third of the one in a light theme.
- **The picture in the hand does not cover what counts.** It is where the hand has taken the row. Over a row onto which it goes, or beside a line, it goes to the side of the pointer. Over a `DropZone` it goes above the pointer as soon as it would lie on the words.
- **What has landed is marked for a moment** by the slot, which stays behind the row or the tile.
- **The rows make room in the layout of the list.** The place of a drop is found in the layout without the room, with the same middle of a row as before. So it depends only on the pointer, nothing jumps back and forth, and `DropBetweenItems` gets the same index as before.
- **Where a drop can also go onto a row, the rows do not move.** Otherwise the row that somebody aims at would run away. There a line with a round start lies between two rows.
- **The picture of a row is a second row** that the list makes for the same item. A visual has one parent, and the row in the list stays where it is.
- **A drop stops at a window, also at one inside of another window** ([plan 22](2026-12-31-ui-22-windows.md)). The person sees another window there, so what is around the area gets nothing that the inner window has not taken. The same counts for Paste and for the start of a drag.
- **The look is one part of the skin**, so an app replaces it without a control and without a renderer for each target.

## 3. Steps

- [x] A rough version of all of section 1 for lists, and of `DropZone`
- [x] The film, dark and light, to the orchestrator
- [x] Decide with the film: room, because the row in the hand covers a line. The owner wants a weaker tint below the content, words that stay readable, and a flight into the tile of a zone
- [x] Tiles, grids and trees
- [x] Keyboard and screen reader: Cut, Paste and Alt with an arrow land in the same way, and say the result
- [x] `DropZone` with all states, its words, its two renderers, its contract and its pictures
- [x] Files and Editor
- [x] The page of the gallery
- [x] Tests: the first frame, no allocation while the pointer moves, no frame when nothing changes
- [x] Docs, `skills/`, `api/`, Timbre
- [ ] The size of `Counter`
- [x] After plan 22 is merged: a drag into, out of and between windows of an area, and over one that a dialog blocks (`DropInnerWindowTests`)
- [x] Two reviews: 35 findings, repaired with tests
- [x] The full checks on the joined main: 12 test projects, 100,000 random actions, all window checks on X11 and Wayland
- [ ] A person: drag files between the app and the Explorer of Windows
