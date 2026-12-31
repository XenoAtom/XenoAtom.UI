# Motion

> What the hand holds is there in the next frame. What follows from a finished action takes a short moment.

An instrument answers the hand at once. A picture that follows a moment later feels slow, also when it is smooth. So nothing glides below the hand: no scroll bar, no slider, no row that the pointer crosses. What appears, leaves or changes its state after a finished action moves, because that shows where it came from. Its value has changed at once, and only the picture takes time: a switch that you press is on while its thumb still moves, and the next click counts.

## One family of times

| Note | Time | Token | For |
|---|---|---|---|
| Grace | 62 ms | `duration.grace` | A press, a menu that closes |
| Sixteenth | 125 ms | `duration.sixteenth` | Hover that leaves, the thumb of a switch, a menu that opens |
| Dotted sixteenth | 188 ms | | A dialog, a pane that opens |
| Eighth | 250 ms | `duration.eighth` | A row that moves |
| Quarter | 500 ms | `duration.quarter` | A page, a large plate |

An app sets one speed for everything with `Application.Motions`, and can change the time of a purpose there, such as all that opens. A control never has a time of its own.

## What moves

| Event | Picture | Time |
|---|---|---|
| The pointer comes, a key goes down | Changes at once | 0 |
| The pointer leaves | Cross-fade | Sixteenth |
| It leaves a row of a list, a menu, a tree | Changes at once, so no trail follows the pointer | 0 |
| A switch | The thumb glides, its ground fades | Sixteenth |
| A menu opens, closes | Opaque from the first frame. It slides 6 units from the side of its key, and goes back there | Sixteenth, grace |
| A step of the wheel, a page, a key that scrolls | Changes at once. An app can ask for a short spring | 0 |
| A tooltip | Waits an eighth in any case, then slides in like a menu. The next ones come at once | Sixteenth |
| A pane, a group | The plate grows and shows more. Text never stretches | Dotted sixteenth |
| A row that moves | Is there at once. An app can let it glide | 0 |
| Rows make room for what somebody drags, and it lands there | The rows go aside, and what the hand has let go goes into the slot. In the hand it never glides | Dotted sixteenth |
| A dialog | Opaque from the first frame. It grows from the place that asked, and what is behind it gets dark | Dotted sixteenth |
| A toast | Comes up 6 units. It stays for 4 seconds, longer below the pointer | Sixteenth |
| Another theme or accent | The old colors fade. Another density is there at once | Sixteenth |

Some things move also when an app has turned the rest off, because they say something that nobody has done by hand:

| What | How | Time |
|---|---|---|
| Waiting | A spinner, but only after an eighth. An arc goes round and grows and shrinks on its way | 1.6 seconds for two turns |
| Nobody knows how long | A piece runs through the bar, always with the same speed | Three beats |
| Progress comes in steps | The front goes evenly to the next one, and is there when the one after it comes | An eighth at most |

What a finger has thrown glides on, too.

## Rules

1. **Motion explains a change**: where it came from, what it belongs to. Nothing moves as decoration, and nothing between a user and an answer.
2. **The hand wins.** A drag, a slider and a scroll follow the hand without a spring. Only what a finger lets go glides on, with the speed of the hand.
3. **A way can turn.** A new target starts from the present place and speed.
4. **Less motion**, when the system asks for it: ways become fades, loops stop. A spinner stands still and fades slowly, so that nobody takes the app for dead. The framework does this in one place.
5. **What is idle draws nothing.**
6. **What the machine does is even.** It has one speed, and no spring. A spinner may be faster and slower inside of its loop, but it never stops, and nobody sees where the loop begins.

## In CSS

A spring is a formula in the framework. For pages, `easing.spring` is its closest curve, with an error of at most 1.6 %. `easing.bounce` goes 4.6 % too far and comes back: only for things that the hand has thrown. A fade is linear: `easing.fade`.
