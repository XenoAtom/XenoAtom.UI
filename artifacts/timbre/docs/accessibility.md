# Accessibility

> A person can use it without a pointer, and another without the screen.

## Keyboard

- Every action works with keys alone. Tab goes from control to control, arrow keys go inside a group: a toolbar, a list, tabs, radio buttons.
- The ring is visible after a key, and not after a click. The light in the seam is always there: it says which plate gets the keys.
- A popup takes the keyboard, Esc closes it, and the keyboard goes back to where it was.
- In a dialog the safe answer has the keyboard, and Esc is the safe answer.

## A color is never alone

| State | Color | And |
|---|---|---|
| Runs, busy, warns, failed | Green, ember, yellow, red | A word beside the lamp |
| Stopped | None | The lamp is an empty square |
| Error in a field | Red line | An icon and a sentence below |
| On | Azure | The thumb is on the right, the box has a check |
| Selected | Azure ground | Bold text in navigation, a line in Marcato |
| Series of a chart | Six colors | The name at the end of each line |

## Contrast

Text has 4.5 : 1 and Lc 60. Shapes that matter have 3 : 1. The numbers are in the guide about color, measured for each pair in the three themes.

**Marcato** is for people who need more. Surfaces are black, text is white, and text has 7 : 1. Lines take the place of light: each plate, key and well has an outline, and the chosen row has one too. The app follows the setting of the system.

## Size and motion

- The smallest area to press is 24 by 24, in Compact. Touch has 40. The area counts, not the picture: a switch takes the height of its row.
- A splitter shows 3 units and takes 9. The arrow keys move it too.
- The interface scales from 1 to 3 without a loss of content.
- With less motion, ways become fades and loops stop. Nothing blinks more than twice in a second.

## What a screen reader gets

| Thing | Says |
|---|---|
| Each control | Role, name, value, states, actions |
| An icon without a word | Its name, which is also its tooltip |
| `Field` | Label, help text and error as one thing |
| A toast | When the reader has finished its sentence |
| An error | At once, if the person caused it now |
| A live number | Only when asked |
| A chart | A title, the last values, and a table |

## Before a control ships

- [ ] It works with the keyboard alone
- [ ] It has a role, a name, a value and its states
- [ ] Three themes, three densities, less motion, right to left, a scale of 3
- [ ] Each state has a sign that is not a color
