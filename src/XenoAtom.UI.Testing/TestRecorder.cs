// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Text;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Testing;

/// <summary>Remembers what a test has done, and writes it into a folder together with what is there. Nothing of a secret gets into it.</summary>
internal sealed class TestRecorder(TestApplication app, TestPlatform platform, TestClock clock, bool recordsChanges) : IDisposable
{
    private const int MaxActions = 100;

    // One folder for each run of the tests, so the records of an earlier one are not mixed with it, and nobody has to delete them.
    private static readonly string s_run = string.Create(CultureInfo.InvariantCulture, $"{DateTime.Now:yyyy-MM-dd-HHmmss}-{Environment.ProcessId}");
    private static readonly Lock s_lock = new();
    private static readonly string[] s_frameworks = ["System.", "Microsoft.", "MSTest", "xunit", "nunit", "TUnit"];

    private readonly Queue<(TimeSpan Time, string? Text, InputEvent Input, bool IsSecret)> _actions = new();
    private readonly IDisposable? _listening = recordsChanges ? app.Inspector.Changes.Listen() : null;
    private readonly HashSet<Key> _secretKeys = [];
    private int _count;
    private string? _before;

    /// <summary>Adds an event, before the application gets it.</summary>
    public void Add(in InputEvent input)
    {
        var isSecret = false;
        if (input.Kind is InputEventKind.KeyDown or InputEventKind.KeyUp)
        {
            // Another control can get the keyboard before the key goes up.
            var wasSecret = _secretKeys.Contains(input.Key) && (input.Kind == InputEventKind.KeyUp || input.IsRepeat);
            isSecret = wasSecret || WritesSecret();
            _ = isSecret && input.Kind == InputEventKind.KeyDown ? _secretKeys.Add(input.Key) : _secretKeys.Remove(input.Key);
        }

        Add(null, input, isSecret);
    }

    /// <summary>Adds a text that the user writes.</summary>
    public void Add(in TextInputEvent text)
        => Add(WritesSecret() ? $"text {text.Kind} of a secret" : string.Create(CultureInfo.InvariantCulture, $"text {text.Kind} \"{text.Text}\""), default, isSecret: false);

    /// <summary>Adds something else that the test does.</summary>
    public void Add(string text) => Add(text, default, isSecret: false);

    /// <summary>Writes the record.</summary>
    /// <param name="folder">The folder with all records.</param>
    /// <param name="reason">Why it is written.</param>
    /// <returns>The new folder of this record.</returns>
    public string Write(string folder, string reason)
    {
        var path = CreateFolder(folder);
        var text = new StringBuilder();
        text.Append("# ").AppendLine(Path.GetFileName(path)).AppendLine();
        text.AppendLine(reason).AppendLine();
        Try("The tree", () => File.WriteAllText(Path.Combine(path, "tree.txt"), GetTree()), "tree.txt", "what was there at the end");
        if (_before is not null)
        {
            Try("The tree before", () => File.WriteAllText(Path.Combine(path, "tree-before.txt"), _before), "tree-before.txt", "what was there before the last action");
        }

        Try("The picture", () => WritePictures(path), "window-1.png", "the last frame of the first window, and so on. What is secret is covered");
        if (_listening is not null)
        {
            Try("The change log", () => File.WriteAllText(Path.Combine(path, "changes.txt"), app.Inspector.Changes.ToString()), "changes.txt", "what has changed, and why");
        }

        text.AppendLine().AppendLine("## What the test did").AppendLine();
        if (_count > _actions.Count)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"The first {_count - _actions.Count} actions are left out.").AppendLine();
        }

        text.AppendLine("| Time | Action |").AppendLine("| ---: | :--- |");
        foreach (var (time, action, input, isSecret) in _actions)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"| {time.TotalMilliseconds:0.#} ms | {(action ?? Describe(input, isSecret)).Replace("|", "\\|", StringComparison.Ordinal).ReplaceLineEndings(" ")} |");
        }

        File.WriteAllText(Path.Combine(path, "record.md"), text.ToString());
        return path;

        // The application has failed, so it can fail here too. The other parts are still worth something.
        void Try(string what, Action write, string file, string meaning)
        {
            try
            {
                write();
                text.AppendLine(CultureInfo.InvariantCulture, $"- `{file}`: {meaning}.");
            }
            catch (Exception exception)
            {
                text.AppendLine(CultureInfo.InvariantCulture, $"- {what} is missing: {exception.GetType().Name}.");
            }
        }
    }

    public void Dispose() => _listening?.Dispose();

    private void Add(string? text, in InputEvent input, bool isSecret)
    {
        _count++;
        if (_actions.Count == MaxActions)
        {
            _actions.Dequeue();
        }

        _actions.Enqueue((clock.Now, text, input, isSecret));
        if (recordsChanges && app.IsRunning)
        {
            try
            {
                _before = GetTree();
            }
            catch (Exception)
            {
                // Code of a visual has failed. The test hears of it elsewhere.
                _before = null;
            }
        }
    }

    private string GetTree() => app.IsRunning ? app.Inspector.Capture(default).ToString() : "The application has ended.";

    private void WritePictures(string path)
    {
        if (!platform.CanLook(TimeSpan.FromSeconds(1)))
        {
            throw new InvalidOperationException("The window thread still works.");
        }

        var count = 0;
        foreach (var screen in platform.Windows)
        {
            // No turn before it: the application could change once more. So a window can have closed, and is still on the screen of the test.
            if (screen.Window is not { Application: not null } window)
            {
                continue;
            }

            count++;
            var picture = app.CaptureFrame(screen) ?? app.Inspector.Render(new PictureRequest { Target = app.Inspector.GetNode(window) }).Bitmap;
            picture?.Save(Path.Combine(path, string.Create(CultureInfo.InvariantCulture, $"window-{count}.png")));
        }
    }

    /// <summary>Gets whether a key goes to something that nobody may read.</summary>
    private bool WritesSecret()
    {
        foreach (var window in app.IsRunning ? app.Application.SystemWindows : [])
        {
            // The next one to get the keyboard can be a secret.
            if (window.IsFocusMoving || (window.FocusedVisual is { } visual && SnapshotBuilder.IsSecret(visual)))
            {
                return true;
            }
        }

        return false;
    }

    private static string Describe(in InputEvent input, bool isSecret)
    {
        var modifiers = input.Modifiers == KeyModifiers.None ? "" : $" with {input.Modifiers}";
        return input.Kind switch
        {
            InputEventKind.KeyDown or InputEventKind.KeyUp => isSecret ? $"{input.Kind} in a secret" : $"{input.Kind} {input.Key}{modifiers}{(input.IsRepeat ? ", held" : "")}",
            InputEventKind.PointerScrolled => string.Create(CultureInfo.InvariantCulture, $"{input.Kind} by {input.Scroll.X},{input.Scroll.Y} at {input.Position.X:0.##},{input.Position.Y:0.##}{modifiers}"),
            _ => string.Create(CultureInfo.InvariantCulture, $"{input.Kind}{(input.Button == PointerButton.None ? "" : $" {input.Button}")} at {input.Position.X:0.##},{input.Position.Y:0.##}{modifiers}{(input.PointerKind == PointerKind.Mouse ? "" : $", {input.PointerKind}")}"),
        };
    }

    private static string CreateFolder(string folder)
    {
        var name = GetTestName();
        lock (s_lock)
        {
            for (var i = 1; ; i++)
            {
                // A test with several rows of data has several records.
                var path = Path.Combine(folder, s_run, i == 1 ? name : string.Create(CultureInfo.InvariantCulture, $"{name}-{i}"));
                if (!Directory.Exists(path))
                {
                    return Directory.CreateDirectory(path).FullName;
                }
            }
        }
    }

    /// <summary>A failure that a test expects comes through the methods of its framework.</summary>
    private static bool IsTestFramework(string? assembly)
        => assembly is null || s_frameworks.Any(prefix => assembly.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    /// <summary>Finds the method that has the application. A native program does not know it.</summary>
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Without the method, the record has another name.")]
    private static string GetTestName()
    {
        foreach (var frame in new StackTrace().GetFrames())
        {
            if (frame.GetMethod() is { DeclaringType: { } type } method && type.Assembly != typeof(TestRecorder).Assembly && !IsTestFramework(type.Assembly.GetName().Name))
            {
                // A local function or a lambda has the name of its method in angle brackets.
                var name = method.Name is ['<', ..] && method.Name.IndexOf('>') is > 1 and var end ? method.Name[1..end] : method.Name;
                while (type.Name.Contains('<', StringComparison.Ordinal) && type.DeclaringType is { } outer)
                {
                    type = outer;
                }

                return string.Concat($"{type.Name}.{name}".Select(static c => char.IsLetterOrDigit(c) || c is '.' or '_' or '-' ? c : '_'));
            }
        }

        return "Test";
    }
}
