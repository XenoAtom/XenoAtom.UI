// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.Reactive.Inspection;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Inspection;

/// <summary>
/// Knows which values of the app are secrets: those that a secret visual follows or has read, such as the <c>State</c> behind a password box. A value that
/// the app copies out of one is not known.
/// </summary>
/// <remarks>
/// What a visual reads while it is drawn belongs to its group. Nobody knows which visual of the group it was, so all of it is a secret when one of them is.
/// </remarks>
internal sealed class SecretValues
{
    // The names of the properties that are secrets. Another one of the same object is none.
    private readonly ConditionalWeakTable<object, HashSet<string>> _owners = [];

    // The secret visuals that were seen, to find them again in a group.
    private readonly List<WeakReference<Visual>> _visuals = [];

    // What was visited on the way from one visual. The next time a function can have read something else.
    private readonly HashSet<Binding> _visited = [];

    /// <summary>Gets whether a value is one.</summary>
    public bool Contains(Binding value) => Contains(value.Owner, value.Accessor.Name);

    /// <summary>Gets whether a property of an object is one. All properties of a secret visual are.</summary>
    public bool Contains(object owner, string property)
        => (_owners.TryGetValue(owner, out var properties) && properties.Contains(property)) || (owner is Visual visual && SnapshotBuilder.IsSecret(visual));

    /// <summary>Gets whether a value is one, or can have one in it because it follows one or is made from it.</summary>
    public bool IsMadeFromOne(Binding value) => Contains(value) || GetBehind(value).Exists(Contains);

    /// <summary>Gets all values that can be in another one: what it follows, and what its function has read, also through other functions.</summary>
    public static List<Binding> GetBehind(Binding value)
    {
        var behind = new List<Binding>();
        var seen = new HashSet<Binding> { value };
        Follow(value);
        return behind;

        void Follow(Binding current)
        {
            foreach (var next in GetNext(current))
            {
                if (!IsStyle(next) && seen.Add(next))
                {
                    behind.Add(next);
                    Follow(next);
                }
            }
        }

        static IEnumerable<Binding> GetNext(Binding value)
        {
            if (value.Owner is TextBlock label && value.Accessor.Name == nameof(TextBlock.Layout))
            {
                // The runs of a label do not remember that they have read its own text.
                return label.GetRuns().SelectMany(ReactiveInspector.GetReads).Append(label.Bind.Text);
            }

            // Whether a button can be used does not tell the text from which a function has found it out.
            return ReactiveInspector.TryGetValue(value, out var now) && now is bool or Enum && value.Owner is ReactiveValue and not PropertyOverride ? [] : GetSources(value);
        }
    }

    /// <summary>Looks at all secret visuals of an application.</summary>
    public void Find(Application application)
    {
        foreach (var window in application.Windows)
        {
            Find(window);
            foreach (var layer in window.Layers)
            {
                Find(layer);
            }
        }

        void Find(Visual visual)
        {
            if (SnapshotBuilder.IsSecret(visual))
            {
                Add(visual);
            }

            foreach (var child in visual.UntrackedChildren)
            {
                Find(child);
            }
        }
    }

    /// <summary>Remembers what a secret visual follows and has read.</summary>
    /// <returns>Whether there was something new.</returns>
    public bool Add(Visual visual)
    {
        _visuals.RemoveAll(static known => !known.TryGetTarget(out _));
        if (!_visuals.Exists(known => known.TryGetTarget(out var other) && ReferenceEquals(other, visual)))
        {
            _visuals.Add(new WeakReference<Visual>(visual));
        }

        _visited.Clear();
        var isNew = visual.Group is { } group && AddReads(group);
        foreach (var run in visual.GetRuns())
        {
            isNew |= AddReads(run);
        }

        var properties = new BindingReader();
        visual.VisitProperties(properties);
        foreach (var property in properties.Bindings)
        {
            isNew |= Add(property);
        }

        return isNew;
    }

    /// <summary>Remembers what a group has read that was recorded now, when a secret visual is in it.</summary>
    /// <returns>Whether there was something new.</returns>
    public bool Add(RecordRun group)
    {
        foreach (var known in _visuals)
        {
            if (known.TryGetTarget(out var visual) && ReferenceEquals(visual.Group, group) && SnapshotBuilder.IsSecret(visual))
            {
                _visited.Clear();
                return AddReads(group);
            }
        }

        return false;
    }

    private bool AddReads(Run run)
    {
        var isNew = false;
        foreach (var read in ReactiveInspector.GetReads(run))
        {
            // Another visual in the group has read its own properties, such as its text.
            if (run is not RecordRun || read.Owner is not Visual)
            {
                isNew |= Add(read);
            }
        }

        return isNew;
    }

    private bool Add(Binding value)
    {
        if (IsStyle(value) || !_visited.Add(value))
        {
            return false;
        }

        // The text of another visual can be one. Its size and whether it is enabled are none, although this visual has read them.
        var isNew = (value.Owner is not Visual || IsText(value)) && _owners.GetValue(value.Owner, static _ => []).Add(value.Accessor.Name);
        foreach (var source in GetSources(value))
        {
            isNew |= Add(source);
        }

        return isNew;
    }

    /// <summary>Gets the value that another one follows, or those that its function has read.</summary>
    public static Binding[] GetSources(Binding value) => ReactiveInspector.GetOrigin(value).Source is { IsEmpty: false } source ? [source] : value.Owner switch
    {
        PropertyOverride change => change.Source.IsEmpty ? [] : [change.Source],
        ReactiveValue owner => ReactiveInspector.GetReads(owner),
        _ => [],
    };

    /// <summary>Gets whether a value is a text now.</summary>
    public static bool IsText(Binding value) => ReactiveInspector.TryGetValue(value, out var now) && now is string or ShownText;

    /// <summary>Gets whether a value belongs to a theme, which each visual has read.</summary>
    private static bool IsStyle(Binding value) => value.Owner is ReactiveValue owner && StyleScope.IsStyle(owner);

    /// <summary>Collects the properties of a visual.</summary>
    private sealed class BindingReader : PropertyVisitor
    {
        public List<Binding> Bindings { get; } = [];

        public override void Visit<T>(Binding<T> property, PropertyText<T> text) => Bindings.Add(property);
    }
}
