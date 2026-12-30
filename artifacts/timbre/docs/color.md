# Color

> Azure is you. Ember is the machine.

## Which color?

| The thing is | It gets | Role |
|---|---|---|
| The place of the keyboard | An azure line | `accent` |
| Chosen, in the list with the keyboard | An azure ground | `accent-soft` |
| Chosen, in another list | A gray ground | `choice` |
| Below the pointer | A veil over its ground | `hover` |
| The main action of a plate | An azure key | `accent`, `on-accent` |
| A value that you set | Azure up to the value | `accent` |
| Work that runs now | Ember | `signal` |
| A date that the machine knows: today | An ember mark | `signal` |
| A state that lasts | A lamp and a word | `ok`, `caution`, `fault` |
| An action that destroys | Red text on a normal key | `fault-ink` |
| Code | Azure words, violet types, teal methods and properties, green strings, yellow numbers, faint comments | `accent-ink`, `code-type`, `code-name`, `ok-ink`, `caution-ink`, `ink-faint` |
| A match of a search | A yellow ground | `caution-soft` |
| Everything else | Ink | `ink`, `ink-soft`, `ink-faint` |

If a color is not in this table, the thing needs no color.

## A theme from one accent

Each role has a fixed lightness and chroma in OKLCH. Another accent changes the hue of the azure roles and nothing else. Two colors with the same lightness look equally light, so the contrast of text holds for each hue.

You and the machine must stay apart. When an accent comes closer than 40° to ember, ember takes the hue of azure.

## Contrast of text

At least 4.5 : 1 by WCAG 2.2, and at least Lc 60 by APCA. Marcato has at least 7 : 1. The second method is stricter for small light text on a dark ground, where the first one is too kind.

| Pair | Aubade | Nocturne | Marcato |
|---|---|---|---|
| `ink` on `plate` | 15.1 : 1, Lc 96 | 15.4 : 1, Lc 97 | 21.0 : 1, Lc 108 |
| `ink` on `plate-low` | 13.7 : 1, Lc 89 | 16.4 : 1, Lc 97 | 21.0 : 1, Lc 108 |
| `ink` on `well` | 12.9 : 1, Lc 85 | 17.6 : 1, Lc 98 | 21.0 : 1, Lc 108 |
| `ink` on `key` | 16.8 : 1, Lc 103 | 11.8 : 1, Lc 93 | 17.5 : 1, Lc 107 |
| `ink` on `float` | 16.4 : 1, Lc 101 | 13.5 : 1, Lc 95 | 21.0 : 1, Lc 108 |
| `ink` on `choice` | 10.8 : 1, Lc 75 | 12.6 : 1, Lc 94 | 12.5 : 1, Lc 102 |
| `ink` on `accent-soft` | 12.0 : 1, Lc 81 | 9.4 : 1, Lc 88 | 11.2 : 1, Lc 99 |
| `ink-soft` on `plate` | 7.7 : 1, Lc 81 | 10.5 : 1, Lc 72 | 17.5 : 1, Lc 95 |
| `ink-soft` on `plate-low` | 6.9 : 1, Lc 75 | 11.2 : 1, Lc 73 | 17.5 : 1, Lc 95 |
| `ink-soft` on `float` | 8.3 : 1, Lc 87 | 9.2 : 1, Lc 70 | 17.5 : 1, Lc 95 |
| `ink-soft` on `well` | 6.5 : 1, Lc 71 | 12.0 : 1, Lc 73 | 17.5 : 1, Lc 95 |
| `ink-soft` on `choice` | 5.5 : 1, Lc 61 | 8.6 : 1, Lc 70 | 10.5 : 1, Lc 88 |
| `ink-soft` on `accent-soft` | 6.1 : 1, Lc 67 | 6.4 : 1, Lc 64 | 9.3 : 1, Lc 86 |
| `ink-faint` on `plate` | 5.6 : 1, Lc 73 | 8.7 : 1, Lc 62 | 14.0 : 1, Lc 80 |
| `ink-faint` on `plate-low` | 5.1 : 1, Lc 67 | 9.3 : 1, Lc 62 | 14.0 : 1, Lc 80 |
| `ink-faint` on `well` | 4.8 : 1, Lc 63 | 9.9 : 1, Lc 63 | 14.0 : 1, Lc 80 |
| `ink-faint` on `float` | 6.1 : 1, Lc 79 | 7.6 : 1, Lc 60 | 14.0 : 1, Lc 80 |
| `on-accent` on `accent` | 5.1 : 1, Lc 80 | 9.2 : 1, Lc 60 | 11.0 : 1, Lc 68 |
| `on-accent` on `accent-hover` | 6.5 : 1, Lc 86 | 10.9 : 1, Lc 69 | 13.9 : 1, Lc 80 |
| `on-accent` on `accent-down` | 8.2 : 1, Lc 92 | 6.1 : 1, Lc 44 | 8.6 : 1, Lc 57 |
| `accent-ink` on `plate` | 6.2 : 1, Lc 75 | 10.1 : 1, Lc 70 | 13.5 : 1, Lc 78 |
| `accent-ink` on `float` | 6.7 : 1, Lc 80 | 8.8 : 1, Lc 68 | 13.5 : 1, Lc 78 |
| `accent-ink` on `accent-soft` | 4.9 : 1, Lc 61 | 6.1 : 1, Lc 62 | 7.2 : 1, Lc 69 |
| `signal-ink` on `plate` | 5.5 : 1, Lc 72 | 10.6 : 1, Lc 73 | 14.1 : 1, Lc 80 |
| `signal-ink` on `signal-soft` | 4.8 : 1, Lc 63 | 6.9 : 1, Lc 66 | 8.4 : 1, Lc 74 |
| `ok-ink` on `plate` | 5.7 : 1, Lc 73 | 11.0 : 1, Lc 75 | 16.3 : 1, Lc 90 |
| `ok-ink` on `ok-soft` | 5.3 : 1, Lc 68 | 7.9 : 1, Lc 70 | 10.9 : 1, Lc 85 |
| `caution-ink` on `plate` | 5.4 : 1, Lc 72 | 12.8 : 1, Lc 84 | 17.4 : 1, Lc 94 |
| `caution-ink` on `caution-soft` | 5.1 : 1, Lc 68 | 8.7 : 1, Lc 78 | 10.8 : 1, Lc 89 |
| `ink` on `caution-soft` | 14.2 : 1, Lc 91 | 10.5 : 1, Lc 91 | 13.1 : 1, Lc 103 |
| `code-type` on `plate` | 5.8 : 1, Lc 73 | 9.6 : 1, Lc 67 | 12.3 : 1, Lc 72 |
| `code-name` on `plate` | 5.5 : 1, Lc 72 | 11.6 : 1, Lc 78 | 15.2 : 1, Lc 85 |
| `fault-ink` on `plate` | 5.8 : 1, Lc 72 | 9.1 : 1, Lc 64 | 11.3 : 1, Lc 68 |
| `fault-ink` on `fault-soft` | 5.2 : 1, Lc 65 | 7.2 : 1, Lc 61 | 8.4 : 1, Lc 64 |
| `fault-ink` on `float` | 6.3 : 1, Lc 77 | 7.9 : 1, Lc 62 | 11.3 : 1, Lc 68 |
| `ink` on `fault-soft` | 13.5 : 1, Lc 89 | 12.3 : 1, Lc 93 | 15.6 : 1, Lc 105 |
| `on-signal` on `signal-ink` | 6.2 : 1, Lc 86 | 12.0 : 1, Lc 75 | 14.1 : 1, Lc 81 |
| `on-fault` on `fault-ink` | 6.5 : 1, Lc 85 | 10.4 : 1, Lc 67 | 11.3 : 1, Lc 69 |

One pair is below Lc 60 on purpose: the text of an azure key while it is pressed, in Nocturne and Marcato. That lasts 62 ms, and the text has been read before.

On `choice` and `accent-soft`, `ink-faint` becomes `ink-soft`.

## Contrast of shapes

At least 3 : 1 for everything that must be seen to use a control.

| Pair | Aubade | Nocturne | Marcato |
|---|---|---|---|
| `accent` on `plate` | 4.5 : 1, Lc 66 | 7.9 : 1, Lc 57 | 11.0 : 1, Lc 66 |
| `accent` on `well` | 3.8 : 1, Lc 56 | 9.0 : 1, Lc 59 | 11.0 : 1, Lc 66 |
| `accent` on `chassis` | 3.1 : 1, Lc 43 | 8.9 : 1, Lc 59 | 11.0 : 1, Lc 66 |
| `signal` on `plate` | 3.7 : 1, Lc 59 | 9.0 : 1, Lc 64 | 12.2 : 1, Lc 72 |
| `signal` on `well` | 3.1 : 1, Lc 49 | 10.2 : 1, Lc 65 | 12.2 : 1, Lc 72 |
| `ok` on `plate` | 3.8 : 1, Lc 61 | 10.1 : 1, Lc 70 | 14.6 : 1, Lc 83 |
| `caution` on `plate` | 3.2 : 1, Lc 55 | 12.4 : 1, Lc 82 | 16.1 : 1, Lc 89 |
| `fault` on `plate` | 4.6 : 1, Lc 65 | 5.3 : 1, Lc 41 | 8.4 : 1, Lc 53 |
| `line-strong` on `plate` | 3.9 : 1, Lc 62 | 3.6 : 1, Lc 26 | 13.8 : 1, Lc 79 |
| `line-strong` on `well` | 3.3 : 1, Lc 52 | 4.1 : 1, Lc 28 | 13.8 : 1, Lc 79 |
| `line-strong` on `float` | 4.2 : 1, Lc 68 | 3.1 : 1, Lc 25 | 13.8 : 1, Lc 79 |
| `cap` on `well` | 1.3 : 1, Lc 19 | 2.6 : 1, Lc 15 | 21.0 : 1, Lc 108 |
| `chart-1` on `plate` | 4.5 : 1, Lc 66 | 5.7 : 1, Lc 43 | 11.0 : 1, Lc 66 |
| `chart-2` on `plate` | 3.3 : 1, Lc 56 | 6.2 : 1, Lc 46 | 12.2 : 1, Lc 72 |
| `chart-3` on `plate` | 4.8 : 1, Lc 67 | 4.0 : 1, Lc 31 | 8.9 : 1, Lc 56 |
| `chart-4` on `plate` | 3.4 : 1, Lc 57 | 6.5 : 1, Lc 48 | 16.2 : 1, Lc 89 |
| `chart-5` on `plate` | 5.4 : 1, Lc 71 | 4.4 : 1, Lc 34 | 9.1 : 1, Lc 57 |
| `chart-6` on `plate` | 4.0 : 1, Lc 62 | 5.6 : 1, Lc 42 | 11.4 : 1, Lc 68 |

A cap on a well has less in Aubade and Nocturne. The line on the cap solves it: it has 3 : 1 on the cap, and the value stands where the line is.
