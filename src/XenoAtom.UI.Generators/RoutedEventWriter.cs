// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;

namespace XenoAtom.UI.Generators;

/// <summary>Writes the events of a class and their fluent methods.</summary>
internal static class RoutedEventWriter
{
    private const string Library = "global::XenoAtom.UI.Input";

    /// <summary>Writes the other part of the class.</summary>
    public static string WriteEvents(EquatableArray<RoutedEventModel> events)
    {
        var text = new StringBuilder();
        FluentWriter.BeginFile(text, events[0].Type);
        foreach (var declaration in events[0].Declarations)
        {
            text.Append($"{declaration}\n{{\n");
        }

        for (var i = 0; i < events.Count; i++)
        {
            var routed = events[i];
            text.Append(i > 0 ? "\n" : "");
            text.Append($$"""
                    /// <summary>The event <see cref="{{routed.DocumentationId}}"/>, for <c>AddHandler</c> of a visual around.</summary>
                    {{routed.Accessibility}} static readonly {{Library}}.RoutedEvent<{{routed.HandlerType}}> {{routed.Name}}Event = new("{{routed.Name}}", {{Library}}.RoutingStrategy.{{routed.Strategy}});

                    {{routed.Modifiers}} event {{routed.HandlerType}}? @{{routed.Name}}
                    {
                        add
                        {
                            if (value is not null)
                            {
                                AddHandler({{routed.Name}}Event, value);
                            }
                        }

                        remove
                        {
                            if (value is not null)
                            {
                                RemoveHandler({{routed.Name}}Event, value);
                            }
                        }
                    }

                """.Replace("\r", ""));
        }

        foreach (var _ in events[0].Declarations)
        {
            text.Append("}\n");
        }

        return text.ToString();
    }

    /// <summary>Writes the fluent methods, or returns <see langword="null"/> when there are none.</summary>
    public static string? WriteMethods(EquatableArray<RoutedEventModel> events)
    {
        var type = events[0].Type;
        var text = new StringBuilder();
        var self = FluentWriter.BeginClass(text, type, $"{type.FluentName}Events", "Methods that add handlers for the events of <see cref=\"{0}\"/> and return the object, so that a whole tree is one expression.");
        var isFirst = true;
        foreach (var routed in events)
        {
            if (routed.FluentModifier is null)
            {
                continue;
            }

            text.Append(isFirst ? "" : "\n");
            isFirst = false;
            var (handler, add) = routed.ArgumentType is { } argument
                ? ($"global::System.Action<{argument}>", $"self.AddHandler({type.FullName}.{routed.Name}Event, (_, e) => handler(e))")
                : (routed.HandlerType, $"self.AddHandler({type.FullName}.{routed.Name}Event, handler)");
            text.Append($$"""
                        /// <summary>Adds a handler for <see cref="{{routed.DocumentationId}}"/>.</summary>
                        /// <param name="handler">The handler.</param>
                        /// <returns>The object.</returns>
                        /// <exception cref="global::System.ArgumentNullException"><paramref name="handler"/> is <see langword="null"/>.</exception>
                        {{routed.FluentModifier}} {{self}} On{{routed.Name}}({{handler}} handler)
                        {
                            global::System.ArgumentNullException.ThrowIfNull(handler);
                            {{add}};
                            return self;
                        }

                """.Replace("\r", ""));
        }

        return isFirst ? null : FluentWriter.EndClass(text);
    }
}
