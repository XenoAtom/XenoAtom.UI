# Numbers and charts

> The number is the value. The curve is its story.

## Which one?

| Question | Control |
|---|---|
| How much is it now? | A readout, or a number in a table |
| Is it quiet, busy or rising? | `Sparkline`, beside the number |
| What does it do right now? | `Scope` |
| How close is it to the limit? | `Meter` in a row or a form, `Gauge` where it is one of the few things to look at |
| How has it changed, and against others? | `LineChart` |
| Which one is the largest? | `BarChart` |
| Is it well? | A lamp and a word |

## Tables

- Numbers stand right, words stand left. Titles stand like their column.
- The unit is in the row when units differ, and in the title when they are the same.
- The column that sorts has an arrow. Another click turns it.
- Below the pointer the row gets a veil. Lines between rows are not needed at a height of 28.
- No value is a dash.

## Gauges

- A gauge says one thing that matters. Six in a row say nothing: then it is a table with meters.
- Limits have a place on the arc, with a gap. The color comes on top.
- Rings in each other are at most three, and each has its name.
- A needle is for what moves all the time, such as sound. A band is the quietest one.

## Live values

- What lives is ember. A curve that shows the past is gray in a table, and azure on a chosen row.
- A live number changes at most four times in a second, so that it can be read. Its curve moves in each frame.
- Hidden or finished: it stops, and costs nothing.

## Charts

1. **One axis.** Two measures with different scales are two charts.
2. **At most six series**, in the fixed order of the table below. A color belongs to a thing: when a filter removes one series, the others keep their color.
3. **Names stand at the ends of lines.** A legend is only for what has no end.
4. **Text is ink**, never the color of a series. A small mark in the color stands before it.
5. Lines have 2 units, bars at most 24 with a gap of 2, and a round end of 4 only where the value is. Bars begin at zero.
6. The grid is a hairline, and has three or four lines.
7. The pointer shows the values of one moment, and the arrow keys do the same. One key shows the table.
8. Green, yellow and red as states never color a series.

| Series | Aubade | Nocturne | Marcato | Name |
|---|---|---|---|---|
| 1 | `#0369E1` | `#1C98F0` | `#6CC4FF` | Azure |
| 2 | `#D36300` | `#E67E06` | `#FFB84D` | Ember |
| 3 | `#CB1E5A` | `#DA3870` | `#FF7FA8` | Rose |
| 4 | `#9B7F15` | `#AE9F24` | `#F3E56B` | Yellow |
| 5 | `#7D40C8` | `#9964E5` | `#B79BFF` | Violet |
| 6 | `#18875E` | `#25A473` | `#4FD69B` | Green |

Neighbors in this order stay apart for color-blind readers. I checked it with a simulation of the three kinds, in each theme.
