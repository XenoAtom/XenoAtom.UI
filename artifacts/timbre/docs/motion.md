# Motion

> What you do is there in the next frame. Nothing moves by itself.

An instrument answers the hand at once. A picture that follows a moment later feels slow, also when it is smooth. So a control moves only when an app asks for it, with `Theme.AnimatesControls`. Then its value still changes at once, and only the picture takes time: a switch that you press is on while its thumb still moves, and the next click counts.

## One tempo

| Note | At 120 beats | Token | For |
|---|---|---|---|
| Grace | 62 ms | `duration.grace` | A press, a menu that closes |
| Sixteenth | 125 ms | `duration.sixteenth` | Hover that leaves, the thumb of a switch, a menu that opens |
| Eighth | 250 ms | `duration.eighth` | A pane that opens, a row that moves |
| Quarter | 500 ms | `duration.quarter` | A page, a large plate |

An app sets the tempo, never a single time. At 144 beats everything is faster, and still fits together.

## What moves when an app asks for it

| Event | Picture | Time |
|---|---|---|
| The pointer comes, a key goes down | Changes at once | 0 |
| The pointer leaves | Cross-fade | Sixteenth |
| A switch | The thumb glides, its ground fades | Sixteenth |
| A menu opens, closes | Fades, with a slide of 4 units from its key | Sixteenth, grace |
| A step of the wheel, a page, a key that scrolls | A short spring | Eighth |
| A tooltip | Waits an eighth in any case, then fades in. The next ones come at once | Sixteenth |
| A pane, a group | The plate grows and shows more. Text never stretches | Eighth |
| A row that moves | Glides to its place | Eighth |
| A dialog | Grows from the place that asked | Eighth |
| A toast | Fades. It stays for eight beats in any case, longer below the pointer | Eighth |

Some things move without being asked, because they say something that nobody has done by hand:

| What | How | Time |
|---|---|---|
| Waiting | A spinner, but only after an eighth | Three sixteenths and a rest |
| Nobody knows how long | A piece runs through the bar, always with the same speed | Three beats |
| Progress comes in steps | The front goes evenly to the next one, and is there when the one after it comes | An eighth at most |

What a finger has thrown glides on, too.

## Rules

1. **Motion explains a change**: where it came from, what it belongs to. Nothing moves as decoration, and nothing between a user and an answer.
2. **The hand wins.** A drag, a slider and a scroll follow the hand without a spring. Only what a finger lets go glides on, with the speed of the hand.
3. **A way can turn.** A new target starts from the present place and speed.
4. **Less motion**, when the system asks for it: ways become fades, loops stop. The framework does this in one place.
5. **What is idle draws nothing.**
6. **What the machine does is even.** It has one speed, and no spring. Only a mark that stays at its place, such as in a spinner, goes on and off in steps.

## In CSS

A spring is a formula in the framework. For pages, `easing.spring` is its closest curve, with an error of at most 1.6 %. `easing.bounce` goes 4.6 % too far and comes back: only for things that the hand has thrown. A fade is linear: `easing.fade`.
