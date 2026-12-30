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
internal sealed unsafe partial class MacMenu : IAppMenus
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    // Control, Option and Command. With one of them a key is a shortcut, and Shift alone writes another letter.
    private const nint CommandModifiers = 14 << 17;

    // The methods of Objective-C cannot have an object of .NET. There is one menu bar in a process.
    private static MacMenu? s_current;

    // What the items call. AppKit can still have an item of a menu that has gone, and an item does not keep its target. So it stays as long as the process.
    private static nint s_target;

    // The number of the last item. No number is used again: AppKit can still choose an item of the menus before, and it must not do what another one does now.
    private static nint s_lastItem;

    private readonly Dictionary<IWindowSink, ImmutableArray<SystemMenuItem>> _menus = [];
    private readonly Dictionary<nint, SystemMenuItem> _items = [];
    private readonly List<nint> _shownMenus = [];
    private readonly SdlPlatform _platform;

    // The window whose menus are there, and the one whose menus should be. They differ while a menu is open.
    private IWindowSink? _shown;
    private IWindowSink? _wanted;
    private bool _isStale;

    // When the last key was pressed that a window has got, on the clock of the events of AppKit.
    private double _heardKey;

    public MacMenu(SdlPlatform platform)
    {
        _platform = platform;
        if (s_target == 0)
        {
            var type = objc_allocateClassPair(objc_getClass("NSObject"), "XenoAtomUIMenu", 0);
            class_addMethod(type, sel_registerName("choose:"), (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnChosen, "v@:@");
            objc_registerClassPair(type);
            s_target = Get(type, sel_registerName("new"));
        }

        s_current = this;
    }

    public void Dispose()
    {
        _menus.Clear();
        _wanted = null;
        Update();
        s_current = ReferenceEquals(s_current, this) ? null : s_current;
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
            if (ReferenceEquals(window, _wanted))
            {
                Show(null);
            }

            return;
        }

        _menus[window] = menus;
        if (isActive || _wanted is null || ReferenceEquals(window, _wanted))
        {
            Show(window);
        }
    }

    /// <inheritdoc/>
    public void OnOwnerChanged(IWindowSink window, bool isActive)
    {
        if (!isActive)
        {
            Set(window, [], isActive: false);
        }
        else if (!ReferenceEquals(window, _wanted) && _menus.ContainsKey(window))
        {
            Show(window);
        }
    }

    /// <inheritdoc/>
    public void OnClosed()
    {
        if (_isStale)
        {
            Update();
        }
    }

    /// <summary>
    /// Gets the key as AppKit names it, or an empty text for one that the menu does not show. AppKit listens to each key that it shows, and one without Command, Control or
    /// Option writes a letter, goes somewhere, or chooses an item of an open menu. Only F1 and the others like it do not.
    /// </summary>
    private static string GetKey(KeyGesture gesture)
        => gesture.Key is >= Key.F1 and <= Key.F24 || (gesture.Key != Key.None && (GetModifiers(gesture) & CommandModifiers) != 0) ? GetKey(gesture.Key) : "";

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
        _wanted = window;

        // The user has a menu open. It would close in their hand, and AppKit tells of an item only after the menu has closed.
        _isStale = _platform.IsMenuOpen;
        if (!_isStale)
        {
            Update();
        }
    }

    private void Update()
    {
        var window = _wanted;
        var bar = Get(GetApplication(), sel_registerName("mainMenu"));
        (_shown, _wanted, _isStale) = (bar == 0 ? null : window, bar == 0 ? null : window, false);
        if (bar == 0)
        {
            return;
        }

        var pool = objc_autoreleasePoolPush();
        try
        {
            foreach (var menu in _shownMenus)
            {
                // Somebody else can have changed the bar meanwhile.
                if (Send(bar, sel_registerName("indexOfItem:"), menu) >= 0)
                {
                    Send(bar, sel_registerName("removeItem:"), menu);
                }

                Get(menu, sel_registerName("release"));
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
            Send(result, sel_registerName("setKeyEquivalentModifierMask:"), GetModifiers(item.Gesture));
        }

        if (!hasMenu)
        {
            Send(result, sel_registerName("setTarget:"), s_target);
            Send(result, sel_registerName("setState:"), item.IsChecked ? 1 : 0);
            Send(result, sel_registerName("setTag:"), ++s_lastItem);
            _items.Add(s_lastItem, item);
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

    private static nint GetModifiers(KeyGesture gesture)
    {
        var modifiers = gesture.GetModifiers(KeyboardStyle.Mac);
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
        if (s_current is not { } current)
        {
            return;
        }

        try
        {
            if (current._shown is { } window && current._menus.ContainsKey(window) && current._items.TryGetValue(Get(sender, sel_registerName("tag")), out var item) && !current.IsByHeardKey())
            {
                window.MenuChosen(item);
            }
        }
        catch (Exception exception)
        {
            current._platform.FailLater(exception);
        }
    }

    /// <inheritdoc/>
    public void OnKeyHeard() => _heardKey = GetDouble(GetEvent(), sel_registerName("timestamp"));

    /// <summary>
    /// Gets whether AppKit has chosen an item because of a key that a window has got. SDL hears of each key before the menus, and a control can have used it. The menu must not
    /// do it a second time. SDL hears of no key while a menu is open, and no window gets one while none is active.
    /// </summary>
    private bool IsByHeardKey()
    {
        const int KeyDown = 10;
        return GetEvent() is var e and not 0 && Get(e, sel_registerName("type")) == KeyDown && GetDouble(e, sel_registerName("timestamp")) == _heardKey;
    }

    private static nint GetEvent() => Get(GetApplication(), sel_registerName("currentEvent"));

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
    private static partial double GetDouble(nint target, nint selector);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector, nint value);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint SendText(nint target, nint selector, string text);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Init(nint target, nint selector, nint title, nint action, nint key);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial void Insert(nint target, nint selector, nint item, nint index);
}
