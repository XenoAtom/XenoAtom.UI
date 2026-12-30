# Motion

> The value changes at once. Only the picture takes time.

## Time in note values

A `Motion` says how long something takes, and whether it bounces. All times are note values, so they fit each other. They follow `Theme.Tempo`: with 144 beats per minute everything is faster. These are the times with 120 beats:

| Motion | Time | For |
| :--- | ---: | :--- |
| `Motion.Grace` | 62.5 ms | A press, a menu that closes |
| `Motion.Sixteenth` | 125 ms | A pointer that leaves, the thumb of a switch, a menu that opens |
| `Motion.Eighth` | 250 ms | A pane that opens, a row that moves |
| `Motion.Quarter` | 500 ms | A page, a large plate |

`new Motion(duration, bounce)` makes another one, and `Motion.None` takes no time.

## The formula

`MotionCurve` is the way of one number to its target, as a formula of the time. Nobody counts frames, so a missed one changes nothing. It knows no visual, and a compositor or a game can use it too.

```csharp
var way = MotionCurve.Spring(from: 0, target: 200, speed: 0, start: now, TimeSpan.FromMilliseconds(250), bounce: 0, tolerance: .05);
var (place, speed) = way.GetPoint(now + TimeSpan.FromMilliseconds(100));

// Another target on the way: it goes on from there with the same speed.
way = MotionCurve.Spring(place, target: 80, speed, now + TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(250), bounce: 0, tolerance: .05);
```

| | For | On a new target |
| :--- | :--- | :--- |
| `Spring` | Everything that moves | Keeps its place and its speed |
| `Ease` | A way that must end at an exact time | Keeps both |
| `Linear` | A fade | Keeps its value, the speed changes at once |

- **`End`** is when it has arrived. A spring gets there when it stays within the `tolerance`, about twice its duration for a way of some hundred units. From then on it is exactly at `Target`.
- **The time** is a `TimeSpan` of any clock. The numbers are the same after a thousand years, because only the time since `Start` counts.
- **The formula of a spring** with the duration $d$, the bounce $b$, the way $y_0$ from the target and the speed $v_0$:

$$x(t) = \text{target} + e^{-\zeta\omega t}\left(y_0\cos\omega_d t + \frac{v_0 + \zeta\omega y_0}{\omega_d}\sin\omega_d t\right),\quad \omega = \frac{2\pi}{d},\ \zeta = 1 - b,\ \omega_d = \omega\sqrt{1-\zeta^2}$$
