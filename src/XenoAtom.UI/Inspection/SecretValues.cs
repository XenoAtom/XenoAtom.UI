// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.Reactive.Inspection;

namespace XenoAtom.UI.Inspection;

/// <summary>
/// Knows which values of the app are secrets: those that a secret visual follows or has read, such as the <c>State</c> behind a password box. A value that
/// the app copies out of one is not known.
/// </summary>
internal sealed class SecretValues
{
    // The names of the properties that are secrets. Another one of the same object is none.
    private readonly ConditionalWeakTable<object, HashSet<string>> _owners = [];

    /// <summary>Gets whether a value is one. Visuals tell it themselves.</summary>
    public bool Contains(Binding value) => value.Owner is Visual visual ? SnapshotBuilder.IsSecret(visual) : Contains(value.Owner, value.Accessor.Name);

    /// <summary>Gets whether a property of an object of the app is one.</summary>
    public bool Contains(object owner, string property) => _owners.TryGetValue(owner, out var properties) && properties.Contains(property);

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
        var isNew = false;
        foreach (var run in visual.GetRuns())
        {
            foreach (var read in ReactiveInspector.GetReads(run))
            {
                isNew |= Add(read);
            }
        }

        var properties = new BindingReader();
        visual.VisitProperties(properties);
        foreach (var property in properties.Bindings)
        {
            isNew |= Add(property);
        }

        return isNew;
    }

    private bool Add(Binding value)
    {
        // The theme and the window are no secrets, although each visual has read them.
        if (value.Owner is Visual)
        {
            return ReactiveInspector.GetOrigin(value).Source is { IsEmpty: false } source && Add(source);
        }

        var owner = value.Owner as ReactiveValue;
        if ((owner is not null && StyleScope.IsStyle(owner)) || !_owners.GetValue(value.Owner, static _ => []).Add(value.Accessor.Name))
        {
            return false;
        }

        if (owner is null)
        {
            // The property can follow another value.
            _ = ReactiveInspector.GetOrigin(value).Source is { IsEmpty: false } source && Add(source);
        }
        else
        {
            foreach (var read in ReactiveInspector.GetReads(owner))
            {
                Add(read);
            }
        }

        return true;
    }

    /// <summary>Collects the properties of a visual.</summary>
    private sealed class BindingReader : PropertyVisitor
    {
        public List<Binding> Bindings { get; } = [];

        public override void Visit<T>(Binding<T> property, PropertyText<T> text) => Bindings.Add(property);
    }
}
