// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using XenoAtom.Reactive.Inspection;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Inspection;

/// <summary>
/// Knows which values of the app are secrets: those that a secret visual follows or has read, such as the <c>State</c> behind a password box. A value that
/// the app copies out of one is not known.
/// </summary>
/// <remarks>
/// What a visual reads while it is drawn belongs to its group. Nobody knows which visual of the group it was, so all of it is a secret when one of them is.
/// Only a property of another visual in the group, such as the text of a custom control, is none: most probably that visual has read it itself.
/// </remarks>
internal sealed class SecretValues
{
    // The names of the properties that are secrets. Another one of the same object is none.
    private readonly ConditionalWeakTable<object, Dictionary<string, BindingAccessor>> _owners = [];

    // The secret visuals that were seen, and whether each was one when it was asked the last time. What they follow can change without a run of them.
    private readonly ConditionalWeakTable<Visual, StrongBox<bool>> _visuals = [];
    private readonly Func<Visual, bool> _isKnownAsOne;
    private bool _hasVisuals;

    // What was visited on the way from one visual. The next time a function can have read something else.
    private readonly HashSet<Binding> _visited = [];

    public SecretValues() => _isKnownAsOne = visual => _visuals.TryGetValue(visual, out var isSecret) && isSecret.Value;

    /// <summary>Gets whether a value is one.</summary>
    public bool Contains(Binding value) => Contains(value.Owner, value.Accessor.Name);

    /// <summary>Gets whether a property of an object is one. All properties of a secret visual are.</summary>
    public bool Contains(object owner, string property)
        => (_owners.TryGetValue(owner, out var properties) && properties.ContainsKey(property)) || (owner is Visual visual && IsSecret(visual));

    /// <summary>Gets whether a property of an object is one, as far as the visuals have said until now. No code of a visual runs for this, so the answer is there in the middle of a write.</summary>
    public bool IsKnown(object owner, string property)
        => (_owners.TryGetValue(owner, out var properties) && properties.ContainsKey(property))
            || (owner is Visual visual && (visual.SystemWindow is null || (_hasVisuals && Secrets.Find(visual, _isKnownAsOne) is not null)));

    /// <summary>Gets whether nobody may read a visual, or nobody knows it yet: the constructor of one that is in no window can still run, and a question would run its functions too early.</summary>
    private static bool IsSecret(Visual visual) => visual.SystemWindow is null || SnapshotBuilder.IsSecret(visual);

    /// <summary>Gets whether a value is one, or can have one in it because it follows one or is made from it.</summary>
    public bool IsMadeFromOne(Binding value) => Contains(value) || GetBehind(value).Exists(Contains);

    /// <summary>Gets whether a property of a visual is one, or is made from one, such as the text of a field that shares its value with a secret one.</summary>
    public bool IsMadeFromOne(Visual visual)
    {
        var properties = new BindingReader();
        visual.VisitProperties(properties);
        return IsSecret(visual) || properties.Bindings.Exists(IsMadeFromOne);
    }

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
    /// <returns>Whether there was something new.</returns>
    public bool Find(Application application)
    {
        var isNew = false;
        foreach (var window in application.SystemWindows)
        {
            Find(window);
            foreach (var layer in window.Layers)
            {
                Find(layer);
            }
        }

        return isNew;

        void Find(Visual visual)
        {
            if (SnapshotBuilder.IsSecret(visual))
            {
                isNew |= Add(visual);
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
        _visuals.GetOrCreateValue(visual).Value = true;
        _hasVisuals = true;
        return Follow(visual);
    }

    /// <summary>Remembers a value because a run of a secret visual has read it. The run can have read something else since then.</summary>
    /// <returns>Whether there was something new.</returns>
    public bool AddRead(Run run, Binding value)
    {
        try
        {
            return CanBeOfTheRun(run, value) && Add(value);
        }
        finally
        {
            _visited.Clear();
        }
    }

    /// <summary>Remembers a value that a secret visual has followed.</summary>
    /// <returns>Whether it is new.</returns>
    public bool Add(object owner, BindingAccessor property) => _owners.GetValue(owner, static _ => []).TryAdd(property.Name, property);

    /// <summary>Asks the visuals that were a secret whether they still are.</summary>
    /// <param name="isSecret">Gets whether a visual is one, or belongs to one.</param>
    public void AskKnown(Func<Visual, bool> isSecret)
    {
        if (_hasVisuals)
        {
            foreach (var (visual, isOne) in _visuals)
            {
                if (visual.SystemWindow is not null)
                {
                    isOne.Value = isSecret(visual);
                }
            }
        }
    }

    /// <summary>
    /// Looks again at the secret visuals that were seen. A function can read another value since then, and no run of the visual hears of it before the next frame.
    /// No code of a visual runs for this.
    /// </summary>
    /// <returns>Whether there was something new.</returns>
    public bool AddKnown()
    {
        var isNew = false;
        if (_hasVisuals)
        {
            foreach (var (visual, isOne) in _visuals)
            {
                isNew |= visual.SystemWindow is not null && isOne.Value && Follow(visual);
            }
        }

        return isNew;
    }

    /// <summary>
    /// Gets whether a text, such as the message of an exception, has the text of a secret in it as it is now. No function of the application runs for this. What a
    /// secret is called counts for nothing, so "The password is wrong" quotes no field with the name "Password".
    /// </summary>
    public bool IsQuotedIn(string text)
    {
        using var untracked = Run.Untracked();
        foreach (var (visual, _) in _visuals)
        {
            if (visual.IsQuotedIn(text) || (visual.SystemWindow is not null && Quotes(Secrets.IsSecret(visual) ? SnapshotBuilder.Describe(visual).Value : null)))
            {
                return true;
            }
        }

        foreach (var (owner, properties) in _owners)
        {
            foreach (var (name, accessor) in properties)
            {
                if (!(owner is Visual && name is "Id" or "Name" or "Placeholder" or "Help") && ReactiveInspector.TryGetValue(new Binding(owner, accessor), out var value) && Quotes(GetText(value)))
                {
                    return true;
                }
            }
        }

        return false;

        // A short number, such as a length, is in many texts and tells nothing.
        static string? GetText(object? value) => value as string ?? (value is IFormattable number and not Enum && number.ToString(null, CultureInfo.InvariantCulture) is { Length: >= 4 } digits ? digits : null);

        bool Quotes(string? secret) => !string.IsNullOrEmpty(secret) && text.Contains(secret, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Looks at the secret visuals of a group that was recorded now.</summary>
    /// <param name="root">The root of the group.</param>
    /// <returns>Whether there was something new.</returns>
    public bool AddGroup(Visual root)
    {
        return AddAll(root, SnapshotBuilder.IsSecret(root));

        bool AddAll(Visual visual, bool isSecret)
        {
            var isNew = isSecret && Add(visual);
            foreach (var child in visual.UntrackedChildren)
            {
                if (!child.StartsGroup)
                {
                    isNew |= AddAll(child, isSecret || Secrets.IsSecret(child));
                }
            }

            return isNew;
        }
    }

    /// <summary>
    /// Gets whether a value can say something of a secret. A visual has also read the size of another one and whether it is enabled, and this says nothing.
    /// </summary>
    public static bool CanTell(Binding value) => value.Owner switch
    {
        Visual => !SourceReader.IsOfLayout(value.Accessor.Name)
            && !(ReactiveInspector.TryGetValue(value, out var now) && now is bool or Enum or SizeF64 or PointF64 or RectF64 or InsetsF64 or ThemeColor),

        // Each visual has its cursor and its motions there.
        VisualInput or VisualEffects => false,
        _ => true,
    };

    private bool Follow(Visual visual)
    {
        try
        {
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
        finally
        {
            // It would keep the visual and its values alive.
            _visited.Clear();
        }
    }

    private bool AddReads(Run run)
    {
        var isNew = false;
        foreach (var read in ReactiveInspector.GetReads(run))
        {
            if (CanBeOfTheRun(run, read))
            {
                isNew |= Add(read);
            }
        }

        return isNew;
    }

    /// <summary>Gets whether the secret can have read a value, and not another visual of its group. A text block draws its lines, so it is another visual that has read its text.</summary>
    private static bool CanBeOfTheRun(Run run, Binding read)
        => run is not RecordRun || read.Owner is not Visual owner || !ReferenceEquals(owner.Group, run) || (owner is TextBlock && read.Accessor.Name == nameof(TextBlock.Text));

    private bool Add(Binding value)
    {
        if (IsStyle(value) || !_visited.Add(value))
        {
            return false;
        }

        var isNew = CanTell(value) && Add(value.Owner, value.Accessor);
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

    /// <summary>Gets whether a value belongs to a theme, which each visual has read.</summary>
    private static bool IsStyle(Binding value) => value.Owner is ReactiveValue owner && StyleScope.IsStyle(owner);

    /// <summary>Collects the properties of a visual.</summary>
    private sealed class BindingReader : PropertyVisitor
    {
        public List<Binding> Bindings { get; } = [];

        public override void Visit<T>(Binding<T> property, PropertyText<T> text) => Bindings.Add(property);
    }
}
