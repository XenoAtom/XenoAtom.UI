// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Mcp.Server;

/// <summary>Writes the steps of an agent as C# for <c>XenoAtom.UI.Testing</c>. The text of a secret is never in it.</summary>
internal static class TestWriter
{
    private const string Secret = "\"a secret\"";
    private const string SecretNote = " // The text for a secret is not told. Write one for the test.";

    // They are no text, also in a field for a secret.
    private static readonly Key[] s_keysWithoutText =
    [
        Key.Enter, Key.Tab, Key.Escape, Key.Backspace, Key.Delete, Key.Left, Key.Right, Key.Up, Key.Down, Key.Home, Key.End, Key.PageUp, Key.PageDown,
    ];

    // A method with such a name would hide the type.
    private static readonly string[] s_typesInTests =
    [
        nameof(Role), nameof(Key), nameof(KeyModifiers), nameof(SemanticToggle), nameof(StringComparison), nameof(PointF64), nameof(SizeF64), "RemoteApplication", "TestApplication",
    ];

    public static string Write(string name, string? window, string? program, IReadOnlyList<string>? arguments, IEnumerable<TestStep> steps, IEnumerable<string> expectations)
    {
        var text = new StringBuilder();
        text.Append("using System;\nusing XenoAtom.Drawing;\nusing XenoAtom.UI;\nusing XenoAtom.UI.Accessibility;\nusing XenoAtom.UI.Input;\nusing XenoAtom.UI.Testing;\n\n");
        text.Append("public class ").Append(name).Append("Tests\n{\n    // Put the attribute of your test framework here, such as [TestMethod] or [Fact].\n");
        text.Append("    public void ").Append(name).Append("()\n    {\n        using var app = ");
        text.Append(window is null ? $"RemoteApplication.Start({Quote(program!)}{(arguments is { Count: > 0 } ? $", [{string.Join(", ", arguments.Select(Quote))}]" : "")});" : $"new TestApplication(() => {window});").Append('\n');
        foreach (var step in steps)
        {
            Append((window is null ? null : step.LocalCode) ?? step.Code);
        }

        var hasExpectation = false;
        foreach (var expectation in expectations)
        {
            text.Append(hasExpectation ? "" : "\n        // Each one fails when it is not there.\n");
            hasExpectation = true;
            Append(expectation);
        }

        if (!hasExpectation)
        {
            text.Append("\n        // Say here what must be true now, such as app.Find(Role.Text, \"Saved\"), which fails when it is not there.\n");
        }

        return text.Append("    }\n}\n").ToString();

        void Append(string lines)
        {
            foreach (var line in lines.Split('\n'))
            {
                text.Append("        ").Append(line).Append('\n');
            }
        }
    }

    /// <summary>Writes how to find a node, or <see langword="null"/> when a test cannot find it: it has no role, and no id of its own.</summary>
    public static string? WriteFind(NodeLocator? locator)
    {
        if (locator is null)
        {
            return null;
        }

        var hasRole = EnumNames.TryParse<Role>(locator.Role, out var role) && role != Role.None;
        var arguments = $"Role.{role}{(locator.Name is null ? "" : $", {Quote(locator.Name)}")}";
        return hasRole && locator.Count == 1 ? $"app.Find({arguments})"
            : locator.Id is not null ? $"app.Find({Quote(locator.Id)})"
            : hasRole && locator.Index >= 0 ? string.Create(CultureInfo.InvariantCulture, $"app.FindAll({arguments})[{locator.Index}]")
            : null;
    }

    /// <summary>Writes how to find a window among several, or <see langword="null"/> when it has no title of its own.</summary>
    private static string? WriteFindWindow(NodeLocator? window) => window is { Name: { } title, Count: 1 } ? $"app.FindWindow({Quote(title)})" : null;

    public static TestStep WriteAction(NodeLocator? locator, string actionName, string? value, bool isSecret)
    {
        if (!EnumNames.TryParse<SemanticActions>(actionName, out var action))
        {
            return CreateNote($"The action {actionName}, which this tool does not know. The app is newer.");
        }

        if (WriteFind(locator) is not { } find)
        {
            return CreateNote($"{action} on a node without a role and an id. Give it an id, so that a test finds it.");
        }

        return action switch
        {
            SemanticActions.SetValue => new TestStep(isSecret || locator!.IsSecret ? $"{find}.Fill({Secret});{SecretNote}" : $"{find}.Fill({Quote(value ?? "")});"),
            SemanticActions.GoToItem => new TestStep($"{find}.GoToItem({value});"),
            _ => new TestStep($"{find}.{action}();"),
        };
    }

    /// <summary>Writes input.</summary>
    /// <param name="request">The input.</param>
    /// <param name="probe">What is under the pointer, or what has the keyboard, before the input.</param>
    /// <param name="window">The window of it when several are open.</param>
    /// <param name="isSecret">Whether a text can go into a secret.</param>
    public static TestStep WriteInput(InputRequest request, ProbeResult? probe, NodeLocator? window, bool isSecret)
    {
        var locator = probe?.Locator;
        var hasSeveralWindows = probe is { WindowCount: > 1 };
        _ = EnumNames.TryParseFlags<KeyModifiers>(request.Modifiers, out var modifiers);
        if (request.Kind is InputKind.Key or InputKind.Text)
        {
            var step = WriteKeys(request, locator, modifiers, isSecret);
            if (!hasSeveralWindows)
            {
                return new TestStep(step);
            }

            // Keys go to the active window. The app of an agent gets them in any window, and only a test platform can make another one active.
            _ = EnumNames.TryParseFlags<WindowState>(probe!.WindowState, out var state);
            var local = WriteFindWindow(window) is { } active
                ? $"{active}.Activate();\n{step}"
                : $"{CreateNote("Activate the window here. It has no title of its own, with which a test finds it.").Code}\n{step}";
            return (state & WindowState.Active) != 0
                ? new TestStep(step, local)
                : new TestStep(CreateNote($"{request.Kind} for a window that was not active{(window?.Name is { } title ? $": {title}" : "")}. In a program that runs elsewhere only the active one gets keys.").Code, local);
        }

        var place = request.X is { } x && request.Y is { } y ? $"new PointF64({Write(x)}, {Write(y)})" : null;
        if (modifiers != KeyModifiers.None)
        {
            return CreateNote($"{request.Kind} with {modifiers} held. A test sends the events itself, with app.Send.");
        }

        if (request.Kind == InputKind.Hover && place is not null)
        {
            return !hasSeveralWindows ? new TestStep($"app.MovePointer({place});")
                : WriteFindWindow(window) is { } around ? new TestStep($"{around}.MovePointer({place});")
                : CreateNote("Hover at a place in a window without a title of its own. Give it one, so that a test finds it.");
        }

        if (WriteFind(locator) is not { } find)
        {
            return CreateNote($"{request.Kind} at a place where nothing has a role or an id. Give it an id, so that a test finds it.");
        }

        // A test points at the center.
        var note = place is null ? "" : string.Create(CultureInfo.InvariantCulture, $" // It was at ({request.X:0.##}, {request.Y:0.##}) in the window.");
        var button = EnumNames.TryParse<PointerButton>(request.Button, out var given) ? given : PointerButton.Left;
        return request.Kind switch
        {
            InputKind.Hover => new TestStep($"{find}.Hover();"),
            InputKind.Wheel => new TestStep(Repeat($"{find}.Wheel({Write(request.DeltaX)}, {Write(request.DeltaY)});{note}", request.Count)),
            InputKind.Drag => new TestStep($"{find}.DragTo(new PointF64({Write(request.ToX ?? 0)}, {Write(request.ToY ?? 0)}));{note}"),
            _ when button == PointerButton.Left && request.Count == 2 => new TestStep($"{find}.DoubleClick();{note}"),
            _ when button is PointerButton.Left or PointerButton.Right => new TestStep(Repeat($"{find}.{(button == PointerButton.Left ? "Click" : "RightClick")}();{note}", request.Count)),
            _ => CreateNote($"A click with the button {button}. A test sends the events itself, with app.Send."),
        };
    }

    private static string WriteKeys(InputRequest request, NodeLocator? locator, KeyModifiers modifiers, bool isSecret)
    {
        // Only a node that was named gets the keyboard from the step. A window only says which one is meant.
        var focus = request.Node is null || locator?.Role == nameof(Role.Window) ? ""
            : WriteFind(locator) is { } field ? $"{field}.Focus();\n"
            : $"{CreateNote("Give the keyboard to the right control here. It has no role and no id, so a test does not find it.").Code}\n";
        if (request.Kind == InputKind.Text)
        {
            return focus + (isSecret ? $"app.Type({Secret});{SecretNote}" : $"app.Type({Quote(request.Text ?? "")});");
        }

        if (!EnumNames.TryParse<Key>(request.Key, out var key))
        {
            return CreateNote("A key that is not known.").Code;
        }

        return focus + (isSecret && (modifiers & ~KeyModifiers.Shift) == 0 && !s_keysWithoutText.Contains(key)
            ? "// A key for a secret is not told."
            : Repeat($"app.PressKey(Key.{key}{(modifiers == KeyModifiers.None ? "" : $", {WriteFlags(modifiers)}")});", request.Count));
    }

    public static TestStep WriteProperty(NodeLocator? locator, PropertyRequest request, bool isSecret)
    {
        var note = CreateNote($"The property {request.Property} was changed by a tool ({request.Change}). Change it in the code of the app.").Code;
        if (WriteFind(locator) is not { } find)
        {
            return new TestStep(note);
        }

        var value = request.Value is null ? "null" : isSecret ? Secret : Quote(request.Value);
        var target = $"{find}.Target, {Quote(request.Property)}";
        return new TestStep(note, request.Change switch
        {
            PropertyChange.Set => $"app.Run(() => app.Inspector.SetProperty({target}, {value}));",
            PropertyChange.Override => $"app.Run(() => app.Inspector.OverrideProperty({target}, {value}));",
            _ => $"app.Run(() => app.Inspector.ResetProperty({target}));",
        });
    }

    /// <summary>Writes the size that a window has now.</summary>
    public static TestStep WriteSize(NodeLocator? window, double width, double height) => WriteFindWindow(window) is { } find
        ? new TestStep($"{find}.Resize(new SizeF64({Write(width)}, {Write(height)}));")
        : CreateNote(string.Create(CultureInfo.InvariantCulture, $"Here the window has got the size {width:0.##} × {height:0.##}. Give it a title of its own, so that a test finds it."));

    /// <summary>Writes a wait that has come to its end.</summary>
    public static TestStep WriteWait(NodeFilter filter, bool isGone, NodeInfo? found)
    {
        if (filter.IsEmpty)
        {
            return new TestStep("app.FinishMotion();");
        }

        var not = isGone ? "!" : "";
        if (filter is { Id: { } only, Role: null, Name: null, Text: null, Type: null })
        {
            return new TestStep($"app.WaitUntil(() => {not}app.Exists({Quote(only)}));");
        }

        // What is there has a role, also when nobody has asked for it.
        if ((!EnumNames.TryParse<Role>(filter.Role, out var role) && !EnumNames.TryParse(found?.Role, out role)) || role == Role.None)
        {
            return CreateNote("Here was a wait. Say what for, with app.WaitUntil.");
        }

        // The whole name says more than a part of it.
        if (filter is { Id: null, Type: null } && found is { Name: { Length: < 400 } name } && (filter.Text is null || name.Contains(filter.Text, StringComparison.OrdinalIgnoreCase)))
        {
            return new TestStep($"app.WaitUntil(() => app.Exists(Role.{role}, {Quote(name)}));");
        }

        var conditions = new List<string>();
        if (filter.Id is { } id)
        {
            conditions.Add($"node.Id == {Quote(id)}");
        }

        if (filter.Type is { } type)
        {
            conditions.Add($"node.Type.Equals({Quote(type)}, StringComparison.OrdinalIgnoreCase)");
        }

        if (filter.Name is { } part)
        {
            conditions.Add(WriteContains("Name", part));
        }

        if (filter.Text is { } text)
        {
            conditions.Add($"({WriteContains("Name", text)} || {WriteContains("Value", text)})");
        }

        return new TestStep($"app.WaitUntil(() => {not}app.Exists(Role.{role}{(conditions.Count == 0 ? "" : $", node => {string.Join(" && ", conditions)}")}));");

        static string WriteContains(string property, string text) => $"node.{property}?.Contains({Quote(text)}, StringComparison.OrdinalIgnoreCase) == true";
    }

    /// <summary>Writes that a node is there as it is now.</summary>
    public static string WriteExpectation(NodeLocator? locator, NodeInfo node)
    {
        if (WriteFind(locator) is not { } find)
        {
            return CreateNote("A node without a role and an id cannot be expected. Give it an id.").Code;
        }

        var parts = new List<string>();
        var isLong = locator!.Name is null && node.Name is not null;
        if (isLong && !locator.IsSecret)
        {
            parts.Add($"Name: {Quote(node.Name!)}");
        }

        if (!locator.IsSecret)
        {
            if (node.Value is { } value)
            {
                parts.Add($"Value: {Quote(value)}");
            }

            if (EnumNames.TryParse<SemanticToggle>(node.Semantics?.Toggle, out var toggle) && toggle != SemanticToggle.None)
            {
                parts.Add($"Toggle: SemanticToggle.{toggle}");
            }

            if (node.Semantics?.Error is { } error)
            {
                parts.Add($"Error: {Quote(error)}");
            }
        }

        if (parts.Count == 0 || !EnumNames.TryParse<Role>(locator.Role, out var role) || role == Role.None)
        {
            // It is a question until somebody asks for something of it.
            return find.StartsWith("app.Find(", StringComparison.Ordinal) ? $"{find};" : $"_ = {find}.Node;";
        }

        // One of several has to be this one, and not another one that has the same.
        if (locator.Count > 1 && locator.Id is null)
        {
            return $"app.WaitUntil(() => {find}.Node is {{ {string.Join(", ", parts)} }});";
        }

        if (locator is { Count: > 1, Id: { } id })
        {
            parts.Insert(0, $"Id: {Quote(id)}");
        }

        if (locator.Name is { } name)
        {
            parts.Insert(0, $"Name: {Quote(name)}");
        }

        return $"app.Find(Role.{role}, node => node is {{ {string.Join(", ", parts)} }});";
    }

    /// <summary>Writes a comment for something that is no code.</summary>
    public static TestStep CreateNote(string text) => new($"// {Flatten(text)}");

    /// <summary>Adds to a step what came of it.</summary>
    public static TestStep AddNote(TestStep step, string note)
    {
        note = $"\n// {Flatten(note)}";
        return new TestStep(step.Code + note, step.LocalCode is null ? null : step.LocalCode + note);
    }

    /// <summary>Gets whether a method with a name would hide a type that the test uses.</summary>
    /// <param name="name">The name.</param>
    /// <param name="window">The code that creates the window, or <see langword="null"/>.</param>
    public static bool IsTaken(string name, string? window)
    {
        if (s_typesInTests.Contains(name))
        {
            return true;
        }

        var start = 0;
        while (window is not null && (start = window.IndexOf(name + ".", start, StringComparison.Ordinal)) >= 0)
        {
            if (start == 0 || !(char.IsLetterOrDigit(window[start - 1]) || window[start - 1] is '_' or '.'))
            {
                return true;
            }

            start++;
        }

        return false;
    }

    /// <summary>Gets whether a text can be the name of a class and a method.</summary>
    public static bool IsName(string text) => text.Length is > 0 and <= 100 && char.IsAsciiLetterUpper(text[0]) && text.All(static character => char.IsAsciiLetterOrDigit(character) || character == '_');

    // A new line in a text of the app would end the comment, and what follows would be code.
    private static string Flatten(string text)
    {
        var line = string.Concat(text.Select(static character => char.IsControl(character) || character is '\u2028' or '\u2029' ? ' ' : character));
        return line.Length > 300 ? line[..300] + "…" : line;
    }

    private static string Repeat(string statement, int count)
        => count == 1 ? statement : string.Create(CultureInfo.InvariantCulture, $"for (var i = 0; i < {count}; i++)\n{{\n    {statement}\n}}");

    private static string WriteFlags(KeyModifiers modifiers) => string.Join(" | ", modifiers.ToString().Split(", ").Select(static name => $"KeyModifiers.{name}"));

    private static string Write(double number) => number.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>Writes a text as a literal. The text comes from the app or from an agent, so nothing in it may end the literal.</summary>
    private static string Quote(string text)
    {
        var literal = new StringBuilder("\"");
        foreach (var character in text)
        {
            if (character is '"' or '\\')
            {
                literal.Append('\\').Append(character);
            }
            else if (char.IsControl(character) || char.IsSurrogate(character) || character is '\u2028' or '\u2029' or '\ufeff')
            {
                literal.Append(CultureInfo.InvariantCulture, $"\\u{(int)character:x4}");
            }
            else
            {
                literal.Append(character);
            }
        }

        return literal.Append('"').ToString();
    }
}
