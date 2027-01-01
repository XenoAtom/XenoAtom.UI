# When something goes wrong

Without a handler an exception that leaves an event handler, a command or a function of a visual ends the app, and `Application.Run` throws it. A viewer goes on, an editor saves a copy:

```csharp
Application.Current.Failed += error =>                 // once, in the function of the first window
{
    Log(error);
    Toast.Show(window, "Something went wrong. Your last action may be incomplete.");
};
```

```csharp
try
{
    Application.Run(Desktop.Default, info, CreateWindow);
}
catch (Exception error)                                // no window is there any more
{
    Log(error);
    Environment.ExitCode = 1;
}
```

- **Expected errors** are caught where they happen, and shown there until it works: `IOException`, `UnauthorizedAccessException`, `HttpRequestException`.
- **A `Component` keeps an exception to itself:** it shows the error in its place, and the rest goes on. Put a preview or a plug-in into one. `OnError(exception)` returns another visual for it.
- **A task that nobody awaits** loses its exception. Await it, or use `BackgroundTask` or `AsyncState<T>`.
- **Write a log file** into a folder `logs` in `Application.Current.Identity!.SettingsFolder`. Read the path at the start: a handler for a crash has no `Application.Current` any more. A `WinExe` has no console.
- **Save work at each change** or every few seconds to a second file, and offer it at the next start. Then a crash costs nothing.
- **Warnings of the framework,** such as two values that change each other forever, go to the debugger.
- **Ask the user before you send** anything. A message of an exception can have names of their files.

More: <https://xenoatom.github.io/ui/docs/errors.md>
