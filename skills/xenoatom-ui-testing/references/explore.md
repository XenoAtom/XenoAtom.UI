# Explore

```csharp
TestApplication.Explore(static () => CreateWindow(new FakeServer()), seed: 1, actions: 500);
```

It clicks, types, drags, scrolls, resizes, closes and lets time go by, at random. It fails for an exception, a layout that differs from that of a new window, a focus that cannot be seen, and an app that never rests. The message has the shortest list of steps that still fails:

```text
The application fails after 3 actions of the seed 1: Three times
  1. click at Button "Bad" [6], 24,60
  2. Press as a screen reader, on Button "Bad" [6] (Focused)
  3. click at Button "Bad" [6] (Focused), 24,60
```

- **The function makes a new model each time.** State in a static field gives failures that do not come back.
- **It presses every button.** Never give it real files, a server, or a real process.
- The same seed does the same. Use a few fixed seeds in the normal tests, and many at night.
- `MinWidth` and `MinHeight` of the window limit how small it gets.
- Write a normal test from the steps, repair the fault, and keep the test.
