# Measure in a test

```csharp
var button = app.Find(Role.Button, "Play");
button.Hover();                                          // once before: the first time creates things
app.LeavePointer();
var bytes = app.Allocations(() =>
{
    button.Hover();
    app.LeavePointer();
});
Assert.AreEqual(0, bytes);

var work = app.CountWork(button.Hover);
Assert.AreEqual(1, work.RecordedGroups);                 // parts that were drawn again
```

- `CountWork` has `Measured`, `Arranged`, `RecordedGroups`, `Frames`, `Rounds`. These are the same on each computer, and times are not. `Rounds` above 1 is a layout that started over.
- `Allocations` needs Release, and in the project of the tests:

```xml
<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>
<TieredCompilation>false</TieredCompilation>
```

- Use the pointer, a key or `app.Run(action)` in it. `Press` and the other actions of a screen reader create objects themselves.

## Leaks

```csharp
var closed = new WeakReference(model);
model = null;
app.ExpectCollected(closed);                             // fails when something still holds it
```

For a window: open it, close it, then `ExpectCollected`. The usual cause is an event of a long-lived object, or a timer that was not stopped in `Closed`.

Measure real times with the published app: skill `xenoatom-ui-inspect`.
