# Plates and density

> Fixed places, and the hand learns them.

## The window

| Place | Plate | Size | Holds |
|---|---|---|---|
| Top | Low | 38 high | App, place, search, buttons of the window |
| Left | Low | 186 wide | The places of the app, in groups |
| Middle | Normal | The rest | The work |
| Right | Normal | 268 wide | Details of what is chosen, its actions at the end |
| Bottom | Low | 26 high | Left: what goes on. Right: what is measured |

- Plates meet at a **seam of 3 units**, and the same 3 units lie between a plate and the edge of the window.
- The seam around the plate that has the keyboard is azure. Only one plate has it.
- A plate has one task and at most one title. Inside, groups are 16 apart, with a hairline between them. There is no box in a box.
- The padding of a plate is 12. Controls are 8 apart, a control and its label 4.
- A label and its field stand on one baseline.

## The width of the window decides

| Width | Shows |
|---|---|
| Below 640 | One plate at a time, with a way back |
| From 640 | Navigation and content |
| From 1200 | Navigation, content and details |

Never ask which machine it is. A small window on a large screen is a small window.

## Density

One setting for the app. It changes heights, text and the space between, and never the order of things.

| | Control | Row | Text | For |
|---|---|---|---|---|
| Compact | 24 | 24 | 12 | Tables all day |
| **Regular** | **28** | **28** | **13** | The default |
| Touch | 40 | 44 | 15 | A finger |

## Corners

A corner inside a corner has the same center: the inner radius is the outer one minus the distance.

| Outer | Distance | Inner |
|---|---|---|
| Window 12 | Seam 3 | Plate 9 |
| Menu 9 | Padding 4 | Chosen row 5 |
| Control 6 | 2 or 3 | Cap 3 |

A plate at the edge of a full screen has no radius there.

## What stands above what

Plates, the light of the seam, menus and tooltips, dialogs, toasts. Only the last three throw a shadow, because only they float. A dialog dims its window, and never blurs it.

What stands at an owner keeps `space.sm` to each edge of the window. When the owner is nearer to an edge, its distance counts, so a menu stays aligned with its title, and nothing jumps while the owner scrolls. The content comes first: the space gets smaller before the content is cut. A window of its own needs no such space.
