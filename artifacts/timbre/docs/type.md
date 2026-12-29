# Type

> One font, two voices.

[Recursive](https://github.com/arrowtype/recursive) is a variable font with an axis from proportional to monospaced. Both ends are one design, so they stand together in one line.

| Voice | Speaks for | Says |
|---|---|---|
| **Sans** | People | Titles, labels, sentences |
| **Mono** | The machine | Numbers, units, keys, code, names in a log, engraved labels |

## The styles

| Style | Voice | Size / line | Weight | For |
|---|---|---|---|---|
| `display` | Sans | 34 / 40 | 700 | The one large title of a page or of a first run. Never in a window with work in it. |
| `headline` | Sans | 26 / 32 | 650 | The title of a page in Settings, the title of a large dialog. |
| `title` | Sans | 20 / 26 | 650 | The title of a dialog. |
| `heading` | Sans | 16 / 20 | 650 | The title of a plate. |
| `subheading` | Sans | 13 / 18 | 600 | The name of a thing above its details. |
| `body-lg` | Sans | 15 / 24 | 400 | Text to read: help, release notes. |
| `body` | Sans | 13 / 18 | 400 | The text of the interface. |
| `body-sm` | Sans | 12 / 16 | 400 | The second line of a row, a help text below a field. |
| `label` | Sans | 13 / 18 | 500 | The text on a key. |
| `caption` | Mono | 11.5 / 16 | 400 | The status bar, times, small numbers. |
| `overline` | Mono | 10.5 / 16 | 500 | Engraved labels, in capitals: the name of a group or of a column. |
| `code` | Mono | 12.5 / 18 | 400 | Code, paths, names of services in a log. |
| `numeric` | Mono | 12.5 / 18 | 500 | A value in a table or in a field. All digits have one width. |
| `readout` | Mono | 20 / 24 | 600 | The number that a plate is about. |

## Rules

1. **The weight says what is chosen.** A letter keeps its width from 300 to 800, so nothing moves when a row becomes bold.
2. **All digits have one width.** Numbers stand right in their column. A number that changes needs no layout.
3. **The unit is quiet.** Weight 400, `ink-faint`, 3 units after the number. The percent sign is a unit.
4. **Engraved labels name groups and columns.** Capitals of 10.5 with a tracking of 0.06 em, three words at most. The style makes the capitals: write them in normal letters, for screen readers.
5. **One size for the interface: 13.** A title differs by weight first, then by size.
6. **Text to read** has 15 units, a line of 24, and is at most 640 wide.
7. **Emphasis is weight.** There are no italics and no underlines, except for links.

| Density | Text | Second line | Number |
|---|---|---|---|
| Compact | 12 | 11 | 11.5 |
| Regular | 13 | 12 | 12.5 |
| Touch | 15 | 13.5 | 14 |

## Files and rights

`assets/fonts/Recursive-Sans.woff2` and `Recursive-Mono.woff2` hold 264 characters for Latin languages and the signs of keys. Their license, the SIL Open Font License 1.1, is `Recursive-license.txt` beside them. For other scripts the font of the system follows, in each voice.
