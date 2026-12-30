// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SystemApp.Model;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace SystemApp.Views;

/// <summary>The commands for one process or service: the one that is selected, or the one of a window.</summary>
internal sealed class EntryActor
{
    private static readonly DialogButton s_end = new("End it") { IsDangerous = true };
    private static readonly DialogButton s_keep = new("Keep it") { IsSafe = true };

    private readonly SystemSession _session;
    private readonly Func<Entry?> _get;

    public EntryActor(SystemSession session, Func<Entry?> get, Action<Entry>? open)
    {
        (_session, _get) = (session, get);
        Start = new Command("Start", context => ActAsync(context, EntryActions.Start)) { Icon = Icons.Play, CanExecute = () => Can(EntryActions.Start), Importance = CommandImportance.High };
        Stop = new Command("End…", context => ActAsync(context, EntryActions.Stop)) { Icon = Icons.Stop, Gesture = KeyGesture.Primary(Key.E), CanExecute = () => Can(EntryActions.Stop), Importance = CommandImportance.High };
        ForceStop = new Command("End at once…", context => ActAsync(context, EntryActions.ForceStop)) { Icon = Icons.Close, CanExecute = () => Can(EntryActions.ForceStop) };
        Open = open is null ? null : new Command("Open in a window", () => open(_get()!)) { Icon = Icons.External, Gesture = KeyGesture.Primary(Key.O), CanExecute = () => _get() is not null };
    }

    public Command Start { get; }

    public Command Stop { get; }

    public Command ForceStop { get; }

    /// <summary>Gets what opens a window with all about it, or <see langword="null"/> where there is only one window.</summary>
    public Command? Open { get; }

    /// <summary>Gets all commands, in the order of a menu.</summary>
    public IEnumerable<Command> All => Open is null ? [Start, Stop, ForceStop] : [Open, Start, Stop, ForceStop];

    public Menu CreateMenu()
    {
        var menu = new Menu();
        if (Open is not null)
        {
            menu.Add(new MenuItem(Open));
            menu.Add(new MenuSeparator());
        }

        menu.Add(new MenuItem(Start));
        menu.Add(new MenuItem(Stop));
        menu.Add(new MenuItem(ForceStop) { IsDanger = true });
        return menu;
    }

    private bool Can(EntryActions action) => _session.LostSince is null && _get()?.Can(action) == true;

    private async Task ActAsync(CommandContext context, EntryActions action)
    {
        if (_get() is not { } entry || context.Source?.Window?.Content is not { } owner)
        {
            return;
        }

        // The run that the user sees now. While the question is open, its id can go to another program.
        var run = entry.Sample.Run;
        if (action != EntryActions.Start)
        {
            var details = action == EntryActions.Stop ? "It is asked to end, and can save its work before." : "What it has not saved is lost.";
            var name = run is { } seen && entry.Key.Service is null ? $"{entry.Sample.Name} ({seen.Id})" : entry.Sample.Name;
            if (await Dialog.AskAsync(owner, $"End {name}?", details, s_end, s_keep) != s_end)
            {
                return;
            }
        }

        // The connection can go meanwhile. Then nobody knows what the answer is about, also when the computer answers again.
        var result = _session.LostSince is null ? await _session.ActAsync(entry, run, action) : null;
        if (result != ActionResult.Done && owner.Window is not null)
        {
            Toast.Show(owner, $"{entry.Sample.Name}: {(result is { } known ? SystemSession.GetText(known) : "The computer does not answer.")}");
        }
    }
}
