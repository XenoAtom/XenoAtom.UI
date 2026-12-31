// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections;
using System.Collections.Immutable;
using System.Globalization;
using XenoAtom.Reactive.Inspection;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Inspection;

/// <summary>Follows values to where they come from.</summary>
internal sealed class SourceReader(SecretValues secrets)
{
    // An agent and a panel in a window show a part of it. The rest is one more question away.
    private const int MaxDepth = 8;
    private const int MaxSources = 100;
    private const int MaxTextLength = 200;

    private readonly HashSet<Binding> _seen = [];
    private int _count;

    /// <summary>Gets whether a value must not be told. The secret can be further away than what <see cref="Read(Binding)"/> describes.</summary>
    public bool IsSecret(Binding value) => secrets.IsMadeFromOne(value);

    /// <summary>Gets whether a text has the text of a secret in it, see <see cref="SecretValues.IsQuotedIn"/>.</summary>
    public bool QuotesSecret(string text) => secrets.IsQuotedIn(text);

    /// <summary>Describes a value and all that is behind it.</summary>
    public ValueSource Read(Binding value)
    {
        _seen.Clear();
        _count = 0;
        return Read(value, 0);
    }

    /// <summary>Describes what the runs of a visual have read.</summary>
    public ImmutableArray<RunReads> ReadRuns(Visual visual)
    {
        var runs = ImmutableArray.CreateBuilder<RunReads>();
        foreach (var group in visual.GetRuns().GroupBy(ChangeLog.GetKind))
        {
            Add(group.Key, visual, group);
        }

        if (visual.Group is { } record)
        {
            Add(RunKind.Record, record.Root, [record]);
        }

        return runs.DrainToImmutable();

        void Add(RunKind kind, Visual target, IEnumerable<Run> parts)
        {
            var reads = parts.SelectMany(static run => ReactiveInspector.GetReads(run)).Distinct().Where(IsWorthTelling);
            runs.Add(new RunReads(kind, target.GetNodeRef(), [.. reads.Take(MaxSources).Select(read => Read(read))]));
        }
    }

    /// <summary>Gets a text for a value that was read as an object.</summary>
    public static string GetText(object? value) => value switch
    {
        null => "null",
        string text => Quote(text),
        ShownText { Lines: null } => "null",
        ShownText shown => Quote(shown.Lines.Text.ToString()),
        SizeF64 size => string.Create(CultureInfo.InvariantCulture, $"{size.Width:0.##} × {size.Height:0.##}"),
        IFormattable formattable when value.GetType().IsValueType => formattable.ToString(null, CultureInfo.InvariantCulture),
        bool => (bool)value ? "True" : "False",
        Visual visual => visual.SystemWindow is null ? SnapshotBuilder.GetTypeName(visual) : $"{SnapshotBuilder.GetTypeName(visual)} [{visual.GetNodeRef()}]",
        Delegate function => FunctionPlace.Describe(function),
        ICollection collection => string.Create(CultureInfo.InvariantCulture, $"{SnapshotBuilder.GetTypeName(value)} with {collection.Count} items"),
        _ => SnapshotBuilder.GetTypeName(value),
    };

    /// <summary>Gets a name for a value: with its own name when it has one.</summary>
    public static string GetName(Binding value) => value.Owner switch
    {
        PropertyOverride => "Override",
        ReactiveValue owner when ReactiveInspector.GetFunction(owner) is { } function => owner.Name is null ? FunctionPlace.Describe(function) : $"{value}, {FunctionPlace.Describe(function)}",
        ReactiveValue => value.ToString(),
        _ => $"{SnapshotBuilder.GetTypeName(value.Owner)}.{value.Accessor.Name}",
    };

    /// <summary>
    /// Gets whether somebody learns something from a read. Each visual reads the theme, and each layout the same properties of itself and of what is in it.
    /// </summary>
    private static bool IsWorthTelling(Binding read) => read.Owner switch
    {
        ReactiveValue value => !StyleScope.IsStyle(value),
        Visual => read.Accessor.Name != nameof(TextBlock.Layout) && !IsOfLayout(read.Accessor.Name),

        // A visual keeps some of its own properties there.
        VisualInput or VisualEffects => false,
        _ => true,
    };

    /// <summary>Gets whether each visual has a property of this name, which the layout reads or writes.</summary>
    public static bool IsOfLayout(string property) => property is nameof(Visual.Width) or nameof(Visual.Height) or nameof(Visual.MinWidth) or nameof(Visual.MinHeight)
        or nameof(Visual.MaxWidth) or nameof(Visual.MaxHeight) or nameof(Visual.Margin) or nameof(Visual.HorizontalAlignment) or nameof(Visual.VerticalAlignment)
        or nameof(Visual.Grow) or nameof(Visual.Shrink) or nameof(Visual.IsVisible) or nameof(Visual.Size) or nameof(Visual.Position)
        or nameof(Visual.FlowDirection) or nameof(Visual.IsRightToLeft) or nameof(Visual.ClipToBounds) or "ChildrenVersion" or nameof(Window.Scale);

    private static string Quote(string text)
    {
        text = text.ReplaceLineEndings("\\n");
        return text.Length <= MaxTextLength ? $"\"{text}\"" : $"\"{text.AsSpan(0, char.IsHighSurrogate(text[MaxTextLength - 1]) ? MaxTextLength - 1 : MaxTextLength)}…\"";
    }

    private ValueSource Read(Binding value, int depth)
    {
        _count++;
        var origin = ReactiveInspector.GetOrigin(value);
        var next = SecretValues.GetSources(value);

        // A function can have read a property that follows it.
        var isCut = !_seen.Add(value) || depth >= MaxDepth;
        var sources = ImmutableArray.CreateBuilder<ValueSource>();
        if (!isCut)
        {
            foreach (var source in next)
            {
                if (_count >= MaxSources)
                {
                    isCut = true;
                    break;
                }

                sources.Add(Read(source, depth + 1));
            }
        }

        var isSecret = IsSecret(value);
        var hasValue = ReactiveInspector.TryGetValue(value, out var now);
        var visual = value.Owner as Visual;
        return new ValueSource
        {
            Name = GetName(value),
            Target = visual?.SystemWindow is null ? default : visual.GetNodeRef(),
            Value = !isSecret && hasValue ? GetText(now) : null,
            IsSecret = isSecret,
            Kind = origin.Kind,
            Sources = sources.DrainToImmutable(),
            IsCut = isCut && next.Length > 0,
        };
    }
}
