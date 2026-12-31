// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI;

/// <summary>A field that finds each command of the app by a part of its name, and runs it.</summary>
/// <remarks>
/// <code>
/// var palette = new CommandPalette().Add(menuBar).Add("Services", () => services.Select(s => s.Restart));
/// window.Commands.Add(new Command("Find a command", () => palette.Open(window)) { Gesture = KeyGesture.Primary(Key.K) });
/// </code>
/// <para>
/// It has the commands that can run at the moment when it opens: those of <see cref="Window.GetCommands"/>, so also those of the control with the keyboard, and those that the app has added. In a
/// dialog it has only the ones of the dialog. A command that was added comes in its group, also when the window has it too.
/// </para>
/// <para>The commands that were used last come first. The palette keeps their names, so use the same one each time.</para>
/// </remarks>
public sealed class CommandPalette
{
    // How many of the last ones it keeps. More would be a list to read.
    private const int MostRecent = 5;

    // Where it stands, as a part of the height of the window. So its field stays in view of who looks at the middle.
    private const double Top = .15;

    private readonly List<Action<Finder>> _sources = [];
    private readonly List<(string Group, string Text)> _recent = [];
    private Layer? _layer;

    /// <summary>Called when the palette has closed, whatever the reason was. A command that was chosen runs after this.</summary>
    public event EventHandler? Closed;

    /// <summary>Gets the width. In a small window it is as wide as the window. By default 560.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a finite number above 0.</exception>
    public double Width
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            if (!double.IsFinite(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The width has to be a finite number.");
            }

            field = value;
        }
    } = 560;

    /// <summary>Gets whether it is open.</summary>
    public bool IsOpen => _layer?.IsOpen == true;

    /// <summary>Adds commands that are not in the window, or a name for some that are.</summary>
    /// <param name="group">The name above them.</param>
    /// <param name="find">Finds the commands each time the palette opens. Those that cannot run then are left out.</param>
    /// <returns>The palette.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public CommandPalette Add(string group, Func<IEnumerable<Command>> find)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(find);
        _sources.Add(finder =>
        {
            foreach (var command in find())
            {
                finder.Add(group, command, command.Text, command.Icon, isDanger: false, isThere: null);
            }
        });
        return this;
    }

    /// <summary>Adds what is in the menus of a bar. Each menu is a group, and an item of a menu in it is there as "Recent: Take 7".</summary>
    /// <param name="bar">The bar. It counts only in a window with it, while it can be seen.</param>
    /// <returns>The palette.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="bar"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Items that a <see cref="ForEach{T, TKey}"/> makes are there only while their menu is open, or in the menu bar of macOS. Add their commands with
    /// <see cref="Add(string, Func{IEnumerable{Command}})"/>.
    /// </remarks>
    public CommandPalette Add(MenuBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);
        _sources.Add(finder =>
        {
            if (!ReferenceEquals(bar.SystemWindow, finder.Window) || !bar.IsEffectivelyVisible)
            {
                return;
            }

            foreach (var child in bar.Items)
            {
                if (child is MenuBarItem item && IsThere())
                {
                    finder.Add(item.Text, item.Menu, "", IsThere);
                }

                bool IsThere() => child.IsVisible && child.IsEffectivelyEnabled && bar.IsEffectivelyVisible && ReferenceEquals(child.SystemWindow, finder.Window);
            }
        });
        return this;
    }

    /// <summary>Opens the palette in the upper part of a window. It gives the keyboard back when it closes. One that is open in this window stays as it is.</summary>
    /// <param name="window">The window.</param>
    /// <exception cref="ArgumentNullException"><paramref name="window"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The window is not open, or this is not the UI thread.</exception>
    public void Open(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        window.VerifyAccess();
        if (IsOpen)
        {
            if (ReferenceEquals(_layer!.SystemWindow, window))
            {
                return;
            }

            Close();
        }

        // The commands are for what is behind an open menu.
        window.CloseFloats();
        if (IsOpen)
        {
            // Who has heard that something closes has opened it already.
            return;
        }

        using var untracked = Reactive.Run.Untracked();
        var strings = UIStrings.Of(window);
        var entries = Find(window, strings);
        var content = new PaletteContent(new PaletteSearch(entries, strings.LastUsed), Width, Run, Close);

        // What floats has its corner at a point: the one where a line begins.
        var side = (window.Size.Width - Width) / 2;
        var place = new FloatPlace(window, PopupSide.Bottom, default, new PointF64(window.IsRightToLeft ? window.Size.Width - side - 1 : side, Math.Round(window.Size.Height * Top)));
        try
        {
            Layer.OpenFloat(FloatKind.List, new FloatPlate(content), window.ModalLayer?.Content ?? window, place, isDismissedOutside: true, layer =>
            {
                _layer = layer;
                layer.Closed += _ =>
                {
                    _layer = null;
                    Closed?.Invoke(this, EventArgs.Empty);
                };
            });
        }
        catch when (!IsOpen)
        {
            _layer = null;
            throw;
        }

        if (IsOpen)
        {
            // All could run just before this.
            content.TakeKeyboard();
            foreach (var entry in entries)
            {
                entry.WaitsForKeyboard = !entry.CanRun;
            }
        }
        else
        {
            _layer = null;
        }
    }

    /// <summary>Closes the palette. It does nothing when it is closed.</summary>
    /// <exception cref="InvalidOperationException">This is not the UI thread.</exception>
    public void Close() => _layer?.Close();

    private List<PaletteEntry> Find(Window window, UIStrings strings)
    {
        var finder = new Finder(window, _recent);
        if (window is { ModalLayer: null, IsModal: false })
        {
            foreach (var source in _sources)
            {
                source(finder);
            }
        }

        window.FindCommands((visual, commands) =>
        {
            foreach (var command in commands)
            {
                finder.Add(strings.OtherCommands, command, command.Text, command.Icon, isDanger: false, visual is null ? null : IsThere);
            }

            bool IsThere() => ReferenceEquals(visual.SystemWindow, window) && visual.IsEffectivelyEnabled && visual.IsEffectivelyVisible;
        });

        return finder.Entries;
    }

    private void Run(PaletteEntry entry)
    {
        using var untracked = Reactive.Run.Untracked();
        if (_layer?.SystemWindow is not { } window || !entry.IsEnabled || (!entry.WaitsForKeyboard && entry.Command.CanExecute?.Invoke() == false))
        {
            return;
        }

        // It is for what had the keyboard before, and can open the next thing itself.
        var isFromProgram = window.PersonActedAt is null;
        Close();
        if (!entry.IsThere || !entry.CanRun || !entry.Command.Run(window.FocusedVisual ?? window, isFromProgram))
        {
            return;
        }

        var name = (entry.Group, entry.Text);
        _ = _recent.Remove(name);
        _recent.Insert(0, name);
        if (_recent.Count > MostRecent)
        {
            _recent.RemoveAt(MostRecent);
        }
    }

    /// <summary>Collects the commands that can run.</summary>
    private sealed class Finder(Window window, List<(string Group, string Text)> recent)
    {
        private readonly HashSet<Command> _found = new(ReferenceEqualityComparer.Instance);

        public Window Window => window;

        public List<PaletteEntry> Entries { get; } = [];

        public void Add(string group, Command command, string text, IconData? icon, bool isDanger, Func<bool>? isThere, MenuItem? item = null)
        {
            // The same one can be in a menu and in the window.
            if (text.Length > 0 && command.IsEnabled && _found.Add(command))
            {
                Entries.Add(new PaletteEntry(Entries.Count, command, group, text, icon, isDanger, recent.IndexOf((group, text)), isThere, item));
            }
        }

        public void Add(string group, Menu menu, string before, Func<bool> isThere) => Add(group, menu.ItemsPart, before, isThere);

        private void Add(string group, Visual around, string before, Func<bool> isAroundThere)
        {
            foreach (var child in around.Children)
            {
                // A closed menu is in no window, so each one on the way counts itself. An item with a command follows it, and is asked beside it.
                if (!IsThere() || !child.IsEnabled)
                {
                    continue;
                }

                switch (child)
                {
                    case MenuItem { Submenu: { } submenu } item:
                        Add(group, submenu, $"{before}{item.Text}: ", IsThere);
                        break;
                    case MenuItem { Command: { } command } item:
                        Add(group, command, before + item.Text, item.Icon ?? command.Icon, item.IsDanger, IsThere, item);
                        break;
                    default:
                        Add(group, child, before, IsThere);
                        break;
                }

                bool IsThere() => child.IsVisible && (child is MenuItem { Submenu: null } || child.IsEnabled) && isAroundThere();
            }
        }
    }
}
