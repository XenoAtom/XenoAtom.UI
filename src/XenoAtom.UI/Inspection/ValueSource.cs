// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Text;
using XenoAtom.Reactive.Inspection;

namespace XenoAtom.UI.Inspection;

/// <summary>A value, and where it comes from: up to the values that somebody has written.</summary>
public sealed record ValueSource
{
    /// <summary>
    /// Gets the name: the type and the property such as <c>Service.Memory</c>, a value such as <c>State&lt;Int32&gt; "count"</c>, or the place of a function
    /// such as <c>function in MainWindow.cs:42</c>.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>Gets the visual of a property, or none for a value of the app.</summary>
    public NodeRef Target { get; init; }

    /// <summary>
    /// Gets the value as text. It is <see langword="null"/> for a function that nobody has asked yet or that has failed, and for a secret. The one of a
    /// function is from the last time when it ran.
    /// </summary>
    public string? Value { get; init; }

    /// <summary>Gets whether it is a secret, so its value is not told.</summary>
    public bool IsSecret { get; init; }

    /// <summary>Gets where the value comes from.</summary>
    public ValueOriginKind Kind { get; init; }

    /// <summary>Gets what it follows, or for a function what it has read. For an override it is what the property followed before.</summary>
    public ImmutableArray<ValueSource> Sources { get; init; } = [];

    /// <summary>Gets whether there is more behind it than <see cref="Sources"/> tells, because there are too many or it was told before.</summary>
    public bool IsCut { get; init; }

    /// <summary>
    /// Gets whether it is a function that has read nothing which can change. So its value stays as it is for ever, and most often this is an error: the
    /// function reads a field or a simple property.
    /// </summary>
    public bool ReadsNothing => Kind == ValueOriginKind.Function && Sources.IsEmpty && !IsCut && Value is not null;

    /// <summary>Writes the value, and below it where it comes from.</summary>
    /// <returns>The lines.</returns>
    public override string ToString()
    {
        var text = new StringBuilder();
        Write(this, 0);
        return text.ToString();

        void Write(ValueSource source, int depth)
        {
            if (depth > 0)
            {
                text.Append('\n').Append(' ', depth * 2);
            }

            text.Append(source.Name);
            if (!source.Target.IsNone)
            {
                text.Append(" [").Append(source.Target).Append(']');
            }

            text.Append(source.IsSecret ? " is a secret" : source.Value is { } value ? $" = {value}" : " has no value");
            text.Append(source.ReadsNothing ? " (reads nothing that can change)" : source.Kind == ValueOriginKind.Override ? " (override)" : "");
            foreach (var next in source.Sources)
            {
                Write(next, depth + 1);
            }

            if (source.IsCut)
            {
                text.Append('\n').Append(' ', (depth + 1) * 2).Append('…');
            }
        }
    }
}
