# Time and work

```csharp
app.Find(Role.Button, "Save").Click();
app.Advance(TimeSpan.FromSeconds(2));                    // timers and frames run in their order, at once
```

The clock is `Application.Current.TimeProvider`. It begins on 2026-01-01 at 00:00, or at `TestOptions.Start`. Your code must use it: `Task.Delay(time, Application.Current.TimeProvider)`, `new UITimer(…)`. A `PeriodicTimer` or `DateTime.Now` without it runs in real time.

| Needs time | |
| :--- | :--- |
| `SearchBox.Term` | 125 ms |
| A second `LiveState<T>.Set` | A frame: `app.Advance(TimeSpan.FromMilliseconds(17))` |
| A toast that goes | 4 s |
| A tooltip, a `Spinner` that appears | 250 ms |
| `LiveHistory` | One interval of it for each point |

## Work without real time

Give the view a fake service whose task the test ends:

```csharp
var answer = new TaskCompletionSource<string>();
using var app = TestApplication.Show(new CityView(() => answer.Task));
Assert.IsTrue(app.Exists(Role.Text, "Loading…"));
answer.SetResult("Berlin");                              // or SetException
app.Turn();
Assert.IsTrue(app.Exists(Role.Text, "Berlin"));
```

- Real work of another thread, such as a saved file: `app.WaitUntil(() => app.Exists(Role.Text, "Saved"))`, at most 5 seconds.
- Call an `async` method of the model itself in `app.Run`, so that it comes back to the app. Keep its task, or nobody sees that it has failed:

```csharp
Task load = Task.CompletedTask;
app.Run(() => load = model.LoadAsync());
app.WaitUntil(() => load.IsCompleted);
load.GetAwaiter().GetResult();                           // throws its exception
```

- An exception that nobody handles comes out of the call that led to it, `Click`, `Advance`, `Run`, or the next `Turn` after `SetException`. One inside a `Component` too, unless `new TestOptions { ShowsFailedParts = true }` shows its error view.
- **Has a timer stopped?** Ask `timer.IsRunning` of a `UITimer` that the test can reach. Otherwise, after `app.Advance`, `app.CountWork(() => app.Advance(TimeSpan.FromMinutes(1))).Measured` is 0 in an app that rests. It does not see a timer that changes no value.

## Motion

Nothing moves in a test: after a click everything is at its place. To see it, `new TestOptions { HasMotion = true }`, `app.Advance(TimeSpan.FromMilliseconds(60))` for a moment on the way, and `app.FinishMotion()` for the end.

## Two threads

`new TestOptions { Threads = TestThreads.Two }` draws on a second thread, as a real app does. It finds code that touches visuals from the wrong one. The test stays the same.
