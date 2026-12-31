// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>One thing that a <see cref="StatusBar"/> says: a state with its light, or a value with its unit. One with a command does something when it is pressed.</summary>
/// <remarks>
/// <code>
/// new StatusItem(showFailed) { Lamp = LampState.Fault }.Text(() => $"{failed.Value} failed");
/// new StatusItem("MEM") { Unit = "MiB" }.Value(() => $"{memory.Value}");
/// </code>
/// </remarks>
public sealed partial class StatusItem : Pressable
{
    private readonly HStack _content;

    /// <summary>Initializes a new instance of the <see cref="StatusItem"/> class.</summary>
    /// <param name="text">What it says.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public StatusItem(string text) : this()
    {
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
    }

    /// <summary>Initializes a new instance of the <see cref="StatusItem"/> class with the text of a command, which runs when somebody presses it.</summary>
    /// <param name="command">The command. Give the item another <see cref="Text"/> for one that tells a state.</param>
    /// <exception cref="ArgumentNullException"><paramref name="command"/> is <see langword="null"/>.</exception>
    public StatusItem(Command command) : this()
    {
        ArgumentNullException.ThrowIfNull(command);
        Command = command;
        this.Text(() => command.Text).IsEnabled(() => command.IsEnabled);
        GetInput().Tooltip = new Tooltip(() => command.Description ?? command.Text, command.Gesture);
    }

    /// <summary>Initializes an item that tells what a key does.</summary>
    internal StatusItem(Command command, KeyCap keys) : this(command)
    {
        // The key and the text are there already.
        GetInput().Tooltip = null;
        _content.Insert(0, keys);
    }

    private StatusItem()
    {
        // The words of the item itself say what the light means.
        AddChild(_content = new HStack(
            new Lamp().State(() => Lamp ?? LampState.Off).IsVisible(() => Lamp is not null),
            CreateText(() => Text),
            CreateText(() => Value).Color(() => IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff),
            CreateText(() => Unit)) { Spacing = 6 });
    }

    /// <summary>Gets or sets what it says, such as "45 running" or "MEM".</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Text { get; set; }

    /// <summary>Gets or sets what was measured, which stands out, or <see langword="null"/>.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Value { get; set; }

    /// <summary>Gets or sets the unit of the <see cref="Value"/>, or <see langword="null"/>.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Unit { get; set; }

    /// <summary>Gets or sets the light in front of the text, or <see langword="null"/>. The color is never alone, so the text has to say the state too.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial LampState? Lamp { get; set; }

    /// <summary>Gets what it does when somebody presses it, or <see langword="null"/>.</summary>
    public Command? Command { get; }

    /// <summary>Gets the visual with all of it. A renderer gives it its place and draws it.</summary>
    public Visual ContentPart => _content;

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => Command is not null;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => Command is not null;

    /// <inheritdoc/>
    /// <remarks>A command here is for what has the keyboard, as in a <see cref="ToolBar"/>.</remarks>
    internal override bool IsFocusedByPress => false;

    /// <inheritdoc/>
    protected override bool TakesEnter => true;

    /// <inheritdoc/>
    /// <remarks>It stands in a row, where a pointer that moves would leave a trail.</remarks>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetStatusItem(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.Status;
        semantics.Name = string.Join(' ', new[] { Text, Value, Unit }.Where(static text => !string.IsNullOrEmpty(text)));
        if (Command is not null)
        {
            (semantics.Role, semantics.Actions) = (Role.Button, semantics.Actions | SemanticActions.Press);
        }
    }

    /// <inheritdoc/>
    protected override void OnPress() => Command?.Run(SystemWindow?.FocusedVisual ?? this, isFromProgram: SystemWindow?.PersonActedAt is null);

    private static TextBlock CreateText(Func<string?> text) => new TextBlock { MaxLines = 1 }.Text(text).IsVisible(() => !string.IsNullOrEmpty(text()));
}
