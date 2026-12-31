// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>What a user can do with the windows of a <see cref="WindowArea"/>, for the menu, the toolbar and the command palette of an app.</summary>
/// <remarks>
/// <code>
/// var desk = new WindowArea();
/// var windows = new WindowCommands(desk);
/// var main = new Window("Letters") { Content = desk }.Commands([.. windows.All]);
/// </code>
/// <para>Ctrl+F6 and Ctrl+F4 work in an area without these commands. With them the user finds them too.</para>
/// </remarks>
public sealed class WindowCommands
{
    /// <summary>Initializes a new instance of the <see cref="WindowCommands"/> class.</summary>
    /// <param name="area">The area with the windows.</param>
    /// <exception cref="ArgumentNullException"><paramref name="area"/> is <see langword="null"/>.</exception>
    public WindowCommands(WindowArea area)
    {
        ArgumentNullException.ThrowIfNull(area);
        Next = Create(static strings => strings.NextWindow, area.ActivateNext, () => area.Windows.Count > 1, new KeyGesture(Key.F6, KeyModifiers.Control));
        Previous = Create(static strings => strings.PreviousWindow, area.ActivatePrevious, () => area.Windows.Count > 1, new KeyGesture(Key.F6, KeyModifiers.Control | KeyModifiers.Shift));
        Close = Create(static strings => strings.CloseWindow, () => area.ActiveWindow?.RequestClose(), () => area.ActiveWindow is not null, new KeyGesture(Key.F4, KeyModifiers.Control));
        CloseAll = new Command(UIStrings.English.CloseAllWindows, async () => await area.CloseAllAsync().ConfigureAwait(true)) { CanExecute = HasWindows };
        CloseAll.Bind.Text.BindTo(new WordAccessor(static strings => strings.CloseAllWindows).For(area));
        Tile = Create(static strings => strings.TileWindows, area.Tile, HasWindows, default);
        Cascade = Create(static strings => strings.CascadeWindows, area.Cascade, HasWindows, default);
        All = [Next, Previous, Close, CloseAll, Tile, Cascade];

        bool HasWindows() => area.Windows.Count > 0;

        Command Create(Func<UIStrings, string> word, Action action, Func<bool> canExecute, KeyGesture gesture)
        {
            var command = new Command(word(UIStrings.English), action) { CanExecute = canExecute, Gesture = gesture };
            command.Bind.Text.BindTo(new WordAccessor(word).For(area));
            return command;
        }
    }

    /// <summary>Gets the command that goes to the next window, with Ctrl+F6.</summary>
    public Command Next { get; }

    /// <summary>Gets the command that goes to the window before, with Ctrl+Shift+F6.</summary>
    public Command Previous { get; }

    /// <summary>Gets the command that closes the window that was used last, as its button does, with Ctrl+F4.</summary>
    public Command Close { get; }

    /// <summary>Gets the command that closes all windows of the area. When one of them says no, all stay.</summary>
    public Command CloseAll { get; }

    /// <summary>Gets the command that puts the windows side by side.</summary>
    public Command Tile { get; }

    /// <summary>Gets the command that puts the windows in steps.</summary>
    public Command Cascade { get; }

    /// <summary>Gets all commands.</summary>
    public IReadOnlyList<Command> All { get; }
}
