// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>Shows where somebody is, with all places around: the folders of a path. A press on a part goes there. In a narrow window the parts in the middle are in a menu.</summary>
/// <typeparam name="T">The type of the places. Two that are equal are the same place.</typeparam>
/// <example>
/// <code>
/// new Breadcrumb&lt;Folder&gt;(current, static f => f.Parent, static f => f.Name)
/// {
///     PathText = static f => f.Path,
///     GoToPath = async path => await disk.GoToAsync(path) ? null : "There is no such folder.",
/// }
/// </code>
/// </example>
public sealed partial class Breadcrumb<T> : Breadcrumb
    where T : class
{
    // So deep is nothing but what goes in circles.
    private const int MostParts = 1000;

    private readonly Func<T, T?> _getParent;
    private readonly Func<T, string?> _getText;
    private readonly List<T> _path = [];
    private Action<BreadcrumbPart>? _addTargets;
    private Run? _follow;

    /// <summary>Initializes a new instance of the <see cref="Breadcrumb{T}"/> class.</summary>
    /// <param name="value">Where somebody is, such as a <see cref="State{T}"/>. A press on a part writes it.</param>
    /// <param name="getParent">Gets the place around another one, or <see langword="null"/> for the outer one.</param>
    /// <param name="getText">Gets the name of a place.</param>
    /// <exception cref="ArgumentNullException"><paramref name="getParent"/> or <paramref name="getText"/> is <see langword="null"/>.</exception>
    public Breadcrumb(Source<T?> value, Func<T, T?> getParent, Func<T, string?> getText)
    {
        ArgumentNullException.ThrowIfNull(getParent);
        ArgumentNullException.ThrowIfNull(getText);
        (_getParent, _getText) = (getParent, getText);
        Bind.Value.BindTo(value);
    }

    /// <summary>Called when somebody has gone to another place with a press on a part, and not when the app sets it.</summary>
    [RoutedEvent]
    public partial event EventHandler<ChosenEventArgs<T>>? Chosen;

    /// <summary>Gets or sets where somebody is, or <see langword="null"/> for nowhere.</summary>
    [Bindable]
    public partial T? Value { get; set; }

    /// <summary>Gets or sets what gets the icon of a place, or <see langword="null"/> without icons.</summary>
    [Bindable]
    public partial Func<T, IconData?>? ItemIcon { get; set; }

    /// <summary>Gets or sets what gets the text of a place in the field for a path. Without this it is the name.</summary>
    [Bindable]
    public partial Func<T, string>? PathText { get; set; }

    /// <summary>
    /// Gets or sets what goes to a path that somebody has written, or <see langword="null"/> when nobody can write one. It sets the place itself, and returns why this is not possible, or
    /// <see langword="null"/>. With it, F2 or a press beside the parts opens the field.
    /// </summary>
    [Bindable]
    public partial Func<string, Task<string?>>? GoToPath { get; set; }

    /// <inheritdoc/>
    private protected override bool CanEdit => Bind.GoToPath.Peek() is not null;

    /// <summary>Lets the user drop something on a part, such as files that go into this folder.</summary>
    /// <typeparam name="TData">What a part takes, as with <see cref="DragDropFluent"/>.</typeparam>
    /// <param name="over">Called for each move over a part. It sets <see cref="DropEvent.Effect"/> to <see cref="DropEffect.None"/> where the place takes nothing. The data is <see langword="null"/> as long as nobody knows it.</param>
    /// <param name="drop">Called when it was dropped on a part.</param>
    /// <returns>The breadcrumb.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public Breadcrumb<T> DropOnItems<TData>(Action<DropEvent, T, TData?> over, Action<DropEvent, T, TData> drop)
        where TData : class
    {
        ArgumentNullException.ThrowIfNull(over);
        ArgumentNullException.ThrowIfNull(drop);
        VerifyAccess();
        Action<BreadcrumbPart> add = part => part.Drop<BreadcrumbPart, TData>((e, data) => over(e, GetPlace(part), data), (e, data) => drop(e, GetPlace(part), data));
        _addTargets += add;
        foreach (var part in Parts)
        {
            add(part);
        }

        return this;
    }

    /// <inheritdoc/>
    internal override string? GetText(BreadcrumbPart part) => _getText(GetPlace(part));

    /// <inheritdoc/>
    internal override IconData? GetIcon(BreadcrumbPart part) => ItemIcon?.Invoke(GetPlace(part));

    /// <inheritdoc/>
    private protected override string GetPathText() => Value is not { } place ? "" : PathText is { } get ? get(place) : _getText(place) ?? "";

    /// <inheritdoc/>
    private protected override Task<string?> GoAsync(string path) => Bind.GoToPath.Peek() is { } go ? go(path) : Task.FromResult<string?>(null);

    /// <inheritdoc/>
    private protected override void Choose(BreadcrumbPart part)
    {
        var place = GetPlace(part);
        if (EqualityComparer<T>.Default.Equals(place, Bind.Value.Peek()))
        {
            return;
        }

        if (((Binding)Bind.Value).CanBeWritten())
        {
            Value = place;
        }

        if (HasListener(ChosenEvent))
        {
            Raise(ChosenEvent, new ChosenEventArgs<T>(place));
        }
    }

    /// <inheritdoc/>
    private protected override BreadcrumbPart CreatePart()
    {
        var part = base.CreatePart();
        part.Slot = new State<T>(null!);
        _addTargets?.Invoke(part);
        return part;
    }

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        base.OnAttached();
        _follow = Window!.Queue.Add(Follow);
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        _follow?.Dispose();
        _follow = null;
        base.OnDetached();
    }

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        base.OnReloaded(old);
        if (old is Breadcrumb<T> breadcrumb && ((Binding)Bind.Value).CanBeWritten())
        {
            Value = breadcrumb.Bind.Value.Peek();
        }
    }

    private static T GetPlace(BreadcrumbPart part) => ((State<T>)part.Slot!).Value;

    /// <summary>Finds the places around the value. It runs again when something changes that <c>getParent</c> has read.</summary>
    private void Follow()
    {
        _path.Clear();
        for (var place = Value; place is not null; place = _getParent(place))
        {
            if (_path.Count == MostParts)
            {
                throw new InvalidOperationException($"{this} has more than {MostParts} parts. A place seems to be around itself.");
            }

            _path.Add(place);
        }

        using var untracked = Run.Untracked();
        SetCount(_path.Count);
        for (var i = 0; i < _path.Count; i++)
        {
            ((State<T>)Parts[i].Slot!).Value = _path[^(i + 1)];
        }

        _path.Clear();
    }
}
