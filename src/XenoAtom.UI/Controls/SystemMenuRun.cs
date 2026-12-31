// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Controls;

/// <summary>Tells the window system what is in the menus of a bar, the first time and after each change.</summary>
internal sealed class SystemMenuRun(MenuBar bar) : Run
{
    private readonly Window _window = bar.SystemWindow!;

    // It adds the menus of items to the tree, as a structure does.
    public override int Order => Phase.Build.GetOrder(bar.Depth);

    public override string ToString() => $"Menus of {bar} for the system";

    // Whether no dialog is open.
    private bool _canUse;

    public SystemMenuRun Start()
    {
        // A window has one set of menus. When a view changes, the next bar can come before the last one has gone.
        _window.MenuOwner = this;
        _window.Queue.Enqueue(this);
        return this;
    }

    /// <summary>The bar leaves the window.</summary>
    public void End()
    {
        Dispose();
        if (ReferenceEquals(_window.MenuOwner, this))
        {
            _window.MenuOwner = null;
            _window.View?.SetMenu([]);
        }
    }

    protected override void Execute()
    {
        if (!ReferenceEquals(_window.MenuOwner, this))
        {
            return;
        }

        _canUse = _window.CanUse(bar);
        var menus = ImmutableArray.CreateBuilder<SystemMenuItem>();
        foreach (var child in bar.IsEffectivelyVisible ? bar.Items : [])
        {
            if (child is MenuBarItem { IsVisible: true } item)
            {
                item.HoldMenu();
                menus.Add(new SystemMenuItem(item.Text, Read(item.Menu)) { IsEnabled = item.IsEffectivelyEnabled });
            }
        }

        _window.View?.SetMenu(menus.DrainToImmutable());
    }

    protected override void OnInvalidated(in RunInvalidation invalidation) => _window.Queue.Enqueue(this, invalidation);

    private ImmutableArray<SystemMenuItem> Read(Menu menu)
    {
        var items = ImmutableArray.CreateBuilder<SystemMenuItem>();
        Add(items, menu.ItemsPart);
        return items.DrainToImmutable();
    }

    private void Add(ImmutableArray<SystemMenuItem>.Builder items, Visual around)
    {
        foreach (var child in around.Children)
        {
            if (!child.IsVisible)
            {
                continue;
            }

            switch (child)
            {
                case MenuSeparator:
                    items.Add(SystemMenuItem.Separator);
                    break;
                case MenuItem { Submenu: { } submenu } item:
                    item.HoldSubmenu();
                    items.Add(new SystemMenuItem(item.Text, Read(submenu)) { IsEnabled = item.IsEffectivelyEnabled });
                    break;
                case MenuItem item:
                    items.Add(new SystemMenuItem(item.Text, () => bar.UseFromSystem(item))
                    {
                        IsEnabled = _canUse && item.IsEffectivelyEnabled,
                        IsChecked = item.IsChecked == true,

                        // No system shows two shortcuts one after the other.
                        Gesture = item.Command!.Gesture is { Second: null } keys ? keys.First : default,
                    });
                    break;
                default:
                    Add(items, child);
                    break;
            }
        }
    }
}
