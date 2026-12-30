// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The menu bar of macOS, which all windows of an app share. SDL makes the menu of the app and the one for its windows, and has no interface for others. The menus of the
/// window that the user works with stand between these two. A window without menus leaves those of the last one, as the system does.
/// </summary>
internal sealed unsafe partial class MacMenu
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    // Shift, Control, Option and Command.
    private const nint AllModifiers = 15 << 17;

    // The methods of Objective-C cannot have an object of .NET. There is one menu bar in a process.
    private static MacMenu? s_current;

    private readonly Dictionary<IWindowSink, ImmutableArray<SystemMenuItem>> _menus = [];
    private readonly List<SystemMenuItem> _items = [];
    private readonly List<nint> _shownMenus = [];
    private readonly nint _target;
    private IWindowSink? _shown;

    public MacMenu()
    {
        const string name = "XenoAtomUIMenu";
        var type = objc_getClass(name);
        if (type == 0)
        {
            type = objc_allocateClassPair(objc_getClass("NSObject"), name, 0);
            class_addMethod(type, sel_registerName("choose:"), (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnChosen, "v@:@");
            objc_registerClassPair(type);
        }

        _target = Get(type, sel_registerName("new"));
        s_current = this;
    }

    /// <summary>Changes the menus of a window.</summary>
    /// <param name="window">The window.</param>
    /// <param name="menus">The menus, or nothing when it has none any more.</param>
    /// <param name="isActive">Whether the user works with it.</param>
    public void Set(IWindowSink window, ImmutableArray<SystemMenuItem> menus, bool isActive)
    {
        if (menus.IsDefaultOrEmpty)
        {
            _menus.Remove(window);
            if (ReferenceEquals(window, _shown))
            {
                Show(null);
            }

            return;
        }

        _menus[window] = menus;
        if (isActive || _shown is null || ReferenceEquals(window, _shown))
        {
            Show(window);
        }
    }

    /// <summary>The user works with a window now, or it has gone.</summary>
    public void OnOwnerChanged(IWindowSink window, bool isActive)
    {
        if (!isActive)
        {
            Set(window, [], isActive: false);
        }
        else if (!ReferenceEquals(window, _shown) && _menus.ContainsKey(window))
        {
            Show(window);
        }
    }

    /// <summary>Gets the key as AppKit names it, or an empty text for one that the menu does not show. Enter and Space alone choose the items of an open menu.</summary>
    private static string GetKey(KeyGesture gesture)
        => gesture.Key == Key.None || (gesture.Key is Key.Enter or Key.Space && gesture.GetModifiers(KeyboardStyle.Mac) == KeyModifiers.None) ? "" : GetKey(gesture.Key);

    /// <summary>Gets the key as AppKit names it: a character, or a number of its own in the private part of Unicode.</summary>
    internal static string GetKey(Key key) => key switch
    {
        >= Key.A and <= Key.Z => ((char)('a' + (key - Key.A))).ToString(),
        >= Key.F1 and <= Key.F12 => ((char)(0xF704 + (key - Key.F1))).ToString(),
        >= Key.F13 and <= Key.F24 => ((char)(0xF710 + (key - Key.F13))).ToString(),
        Key.Space => " ",
        Key.Enter => "\r",
        Key.Tab => "\t",
        Key.Escape => "\u001b",
        Key.Backspace => "\b",
        Key.Up => "\uF700",
        Key.Down => "\uF701",
        Key.Left => "\uF702",
        Key.Right => "\uF703",
        Key.Delete => "\uF728",
        Key.Home => "\uF729",
        Key.End => "\uF72B",
        Key.PageUp => "\uF72C",
        Key.PageDown => "\uF72D",
        _ => new KeyGesture(key).ToString(KeyboardStyle.Mac) is { Length: 1 } sign ? sign : "",
    };

    private void Show(IWindowSink? window)
    {
        _shown = window;
        var bar = Get(GetApplication(), sel_registerName("mainMenu"));
        if (bar == 0)
        {
            return;
        }

        var pool = objc_autoreleasePoolPush();
        try
        {
            foreach (var menu in _shownMenus)
            {
                Send(bar, sel_registerName("removeItem:"), menu);
            }

            _shownMenus.Clear();
            _items.Clear();
            if (window is null)
            {
                return;
            }

            // The first one is the menu of the app.
            var index = Math.Min(1, Get(bar, sel_registerName("numberOfItems")));
            foreach (var menu in _menus[window])
            {
                var item = Create(menu);
                Insert(bar, sel_registerName("insertItem:atIndex:"), item, index++);

                // The bar keeps it.
                Get(item, sel_registerName("release"));
                _shownMenus.Add(item);
            }
        }
        finally
        {
            objc_autoreleasePoolPop(pool);
        }
    }

    private nint Create(SystemMenuItem item)
    {
        if (item.IsSeparator)
        {
            var line = Get(objc_getClass("NSMenuItem"), sel_registerName("separatorItem"));
            return Get(line, sel_registerName("retain"));
        }

        var hasMenu = !item.Items.IsDefault;
        var key = GetKey(item.Gesture);
        var result = Init(Get(objc_getClass("NSMenuItem"), sel_registerName("alloc")), sel_registerName("initWithTitle:action:keyEquivalent:"),
            CreateString(item.Text), hasMenu ? 0 : sel_registerName("choose:"), CreateString(key));
        Send(result, sel_registerName("setEnabled:"), item.IsEnabled ? 1 : 0);
        if (key.Length > 0)
        {
            Send(result, sel_registerName("setKeyEquivalentModifierMask:"), GetModifiers(item.Gesture.GetModifiers(KeyboardStyle.Mac)));
        }

        if (!hasMenu)
        {
            Send(result, sel_registerName("setTarget:"), _target);
            Send(result, sel_registerName("setState:"), item.IsChecked ? 1 : 0);
            Send(result, sel_registerName("setTag:"), _items.Count);
            _items.Add(item);
            return result;
        }

        var menu = Send(Get(objc_getClass("NSMenu"), sel_registerName("alloc")), sel_registerName("initWithTitle:"), CreateString(item.Text));

        // Otherwise AppKit decides itself what can be chosen.
        Send(menu, sel_registerName("setAutoenablesItems:"), 0);
        foreach (var child in item.Items)
        {
            var childItem = Create(child);
            Send(menu, sel_registerName("addItem:"), childItem);
            Get(childItem, sel_registerName("release"));
        }

        Send(result, sel_registerName("setSubmenu:"), menu);
        Get(menu, sel_registerName("release"));
        return result;
    }

    private static nint GetModifiers(KeyModifiers modifiers)
    {
        nint result = 0;
        result |= (modifiers & KeyModifiers.Shift) != 0 ? 1 << 17 : 0;
        result |= (modifiers & KeyModifiers.Control) != 0 ? 1 << 18 : 0;
        result |= (modifiers & (KeyModifiers.Alt | KeyModifiers.AltGr)) != 0 ? 1 << 19 : 0;
        return result | ((modifiers & KeyModifiers.System) != 0 ? 1 << 20 : 0);
    }

    private static nint CreateString(string text) => SendText(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), text);

    [UnmanagedCallersOnly]
    private static void OnChosen(nint target, nint selector, nint sender)
    {
        if (s_current is { _shown: { } window } current && (int)Get(sender, sel_registerName("tag")) is var tag && tag >= 0 && tag < current._items.Count && !IsByShortcut(current._items[tag]))
        {
            window.MenuChosen(current._items[tag]);
        }
    }

    /// <summary>
    /// Gets whether AppKit has chosen an item because its shortcut was pressed. SDL hears of each key before the menus, so the window has got it, and a control can have used
    /// it. The menu must not do it a second time.
    /// </summary>
    private static bool IsByShortcut(SystemMenuItem item)
    {
        const int KeyDown = 10;
        var e = Get(GetApplication(), sel_registerName("currentEvent"));
        return e != 0 && Get(e, sel_registerName("type")) == KeyDown && GetKey(item.Gesture) is { Length: > 0 } key
            && (Get(e, sel_registerName("modifierFlags")) & AllModifiers) == GetModifiers(item.Gesture.GetModifiers(KeyboardStyle.Mac))
            && string.Equals(key, Marshal.PtrToStringUTF8(Get(Get(e, sel_registerName("charactersIgnoringModifiers")), sel_registerName("UTF8String"))), StringComparison.OrdinalIgnoreCase);
    }

    private static nint GetApplication() => Get(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));

    [LibraryImport(ObjC)]
    private static partial nint objc_autoreleasePoolPush();

    [LibraryImport(ObjC)]
    private static partial void objc_autoreleasePoolPop(nint pool);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_allocateClassPair(nint parent, string name, nuint extraBytes);

    [LibraryImport(ObjC)]
    private static partial void objc_registerClassPair(nint type);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial byte class_addMethod(nint type, nint selector, nint method, string signature);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Get(nint target, nint selector);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector, nint value);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint SendText(nint target, nint selector, string text);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Init(nint target, nint selector, nint title, nint action, nint key);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial void Insert(nint target, nint selector, nint item, nint index);
}
