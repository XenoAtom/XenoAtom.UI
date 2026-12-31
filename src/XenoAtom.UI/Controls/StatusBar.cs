// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The lowest line of a window: at its start what goes on, at its end what is measured, and between them what the keys do now.</summary>
/// <remarks>
/// <code>
/// new StatusBar(
///     new StatusItem("45 running") { Lamp = LampState.Ok },
///     new StatusItem(showFailed) { Text = "1 failed", Lamp = LampState.Fault })
/// { ShowsKeys = true }
///     .End(new StatusItem("MEM") { Value = "412", Unit = "MiB" })
/// </code>
/// What has no room goes: first the keys, then the items at the end, then those at the start. Of each part the last one goes first.
/// </remarks>
public sealed partial class StatusBar : Control
{
    private readonly OverflowRow _start;
    private readonly OverflowRow _end;
    private Visual? _keys;

    // The commands that the bar shows, and memory for the next ones and for those around them. It looks each time the keyboard goes to another control.
    private List<Command> _found = [];
    private List<Command> _next = [];
    private readonly List<Command> _inner = [];
    private readonly Action<Visual?, CommandCollection> _look;

    /// <summary>Initializes a new instance of the <see cref="StatusBar"/> class.</summary>
    /// <param name="items">What is at its start, mostly <see cref="StatusItem"/>.</param>
    /// <exception cref="ArgumentNullException">One of them is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">One of them is in a visual already.</exception>
    public StatusBar(params ReadOnlySpan<Visual> items)
    {
        _look = Look;
        FocusScope = FocusScope.Group;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        AddChild(_start = new OverflowRow());
        AddChild(_end = new OverflowRow());
        foreach (var item in items)
        {
            Add(item);
        }
    }

    /// <summary>
    /// Gets or sets whether the bar tells what the keys do now. It shows the commands with <see cref="CommandImportance.High"/> that can run and have a <see cref="Command.Gesture"/>, and
    /// others when somebody goes to another part of the window.
    /// </summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool ShowsKeys
    {
        get => _keys is not null;
        set
        {
            VerifyAccess();
            if (value == ShowsKeys)
            {
                return;
            }

            if (_keys is { } old)
            {
                _keys = null;
                RemoveChild(old);
                return;
            }

            _keys = new ForEach<Command, Command>(FindCommands, static command => command, static command => new StatusItem(command.Value, new KeyCap(command.Value.Gesture)), new OverflowRow());
            InsertChild(1, _keys);
        }
    }

    /// <summary>Gets the visual with the items at the start. A renderer gives it its place and draws it.</summary>
    public Visual StartPart => _start;

    /// <summary>Gets the visual with the keys, or <see langword="null"/> without <see cref="ShowsKeys"/>. A renderer gives it its place and draws it.</summary>
    public Visual? KeysPart => _keys;

    /// <summary>Gets the visual with the items at the end. A renderer gives it its place and draws it.</summary>
    public Visual EndPart => _end;

    /// <summary>Adds something at the start, after the others there.</summary>
    /// <param name="item">The visual.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="item"/> is in a visual already.</exception>
    public void Add(Visual item) => _start.Add(item);

    /// <summary>Adds something at the end, after the others there.</summary>
    /// <param name="items">The visuals.</param>
    /// <returns>The bar.</returns>
    /// <exception cref="ArgumentNullException">One of them is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">One of them is in a visual already.</exception>
    public StatusBar End(params ReadOnlySpan<Visual> items)
    {
        foreach (var item in items)
        {
            _end.Add(item);
        }

        return this;
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetStatusBar(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Group;

    /// <summary>Finds what a key does for the visual with the keyboard, and for what is around it.</summary>
    private List<Command> FindCommands()
    {
        if (SystemWindow is not { } window || (window.FocusedVisual is { } focused && IsSelfOrAround(focused)))
        {
            // Who has gone to an item with Tab finds it there.
            return _found;
        }

        _next.Clear();
        _inner.Clear();
        window.FindCommands(_look);
        _inner.Clear();
        (_found, _next) = (_next, _found);
        _next.Clear();
        return _found;
    }

    private void Look(Visual? owner, CommandCollection commands)
    {
        var count = _inner.Count;
        for (var i = 0; i < commands.Count; i++)
        {
            var command = commands[i];
            if (command.Gesture.IsEmpty)
            {
                continue;
            }

            // An inner command has its keys also while it is off. Of two that only begin with the same key, both can be reached.
            var isFree = true;
            for (var j = 0; j < count; j++)
            {
                isFree &= !_inner[j].Gesture.Overlaps(command.Gesture);
            }

            _inner.Add(command);
            if (isFree && command is { Importance: CommandImportance.High, IsEnabled: true })
            {
                _next.Add(command);
            }
        }
    }
}
