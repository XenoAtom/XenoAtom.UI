#!/usr/bin/env python3
"""Plays a screen reader for the checks of real windows. It reads one request in JSON from each line, and answers with one line.

The request has the action "do", the process "pid", and for most of them the title of the "window" and the "name" of what is in it.
"""
import faulthandler
import json
import sys

import gi

# The program ends a reader that does not answer with SIGABRT, and this then shows where it waits.
faulthandler.enable()
gi.require_version("Atspi", "2.0")
from gi.repository import Atspi, Gio, GLib  # noqa: E402

events = []


def enable(is_enabled):
    """Says that a screen reader is there, as the settings of a desktop do."""
    bus = Gio.bus_get_sync(Gio.BusType.SESSION)
    for name in ("IsEnabled", "ScreenReaderEnabled"):
        value = GLib.Variant("(ssv)", ("org.a11y.Status", name, GLib.Variant("b", is_enabled)))
        bus.call_sync("org.a11y.Bus", "/org/a11y/bus", "org.freedesktop.DBus.Properties", "Set", value, None, Gio.DBusCallFlags.NONE, -1, None)


def children(element):
    return [child for child in (element.get_child_at_index(i) for i in range(element.get_child_count())) if child is not None]


def visit(element):
    for child in children(element):
        yield child
        yield from visit(child)


def find_window(request):
    for app in children(Atspi.get_desktop(0)):
        if app.get_process_id() == request["pid"]:
            # Each answer is what the app says now. Only for this app: without a cache, the library waits for itself for ever
            # when an app with a connection of its own joins the bus, as each one with GTK 3 does (at-spi2-core 2.60).
            app.set_cache_mask(Atspi.Cache.NONE)
            for window in children(app):
                if window.get_name() == request["window"]:
                    return window
    return None


def find(request):
    window = find_window(request)
    return next((element for element in visit(window) if element.get_name() == request["name"]), None) if window else None


def read(element):
    states = element.get_state_set()
    text = element.get_text_iface()
    value = Atspi.Text.get_text(text, 0, -1) if text else ""
    if not value and element.get_value_iface():
        value = str(element.get_current_value())
    place = element.get_component_iface()
    box = place.get_extents(Atspi.CoordType.SCREEN) if place else None
    return {
        "role": element.get_role_name(),
        "name": element.get_name(),
        "value": value,
        "description": element.get_description(),
        "isFocused": states.contains(Atspi.StateType.FOCUSED),
        "isEnabled": states.contains(Atspi.StateType.ENABLED) or states.contains(Atspi.StateType.SENSITIVE),
        "isChecked": states.contains(Atspi.StateType.CHECKED),
        "bounds": [box.x, box.y, box.width, box.height] if box else [0, 0, 0, 0],
    }


def answer(request):
    match request["do"]:
        case "enable":
            enable(request["value"])
        case "read":
            window = find_window(request)
            return [read(element) for element in visit(window)] if window else []
        case "press":
            return find(request).do_action(0)
        case "select":
            element = find(request)
            start, end = request["start"], request["start"] + request["length"]
            text = element.get_text_iface()
            return Atspi.Text.set_selection(text, 0, start, end) or Atspi.Text.add_selection(text, start, end)
        case "selection":
            part = Atspi.Text.get_selection(find(request).get_text_iface(), 0)
            return [part.start_offset, part.end_offset - part.start_offset]
        case "set":
            return Atspi.EditableText.set_text_contents(find(request).get_editable_text_iface(), request["value"])
        case "focus":
            window = find_window(request)
            return next((element.get_name() for element in visit(window) if element.get_state_set().contains(Atspi.StateType.FOCUSED)), None) if window else None
        case "events":
            result = events[:]
            events.clear()
            return result
        case other:
            raise ValueError(other)
    return True


def on_event(event):
    try:
        name = event.source.get_name() if event.source else ""
    except GLib.Error:
        name = ""  # It has gone already.
    events.append([event.type, name, event.any_data if isinstance(event.any_data, str) else "", event.detail1, event.detail2])


def on_request(channel, _condition):
    line = channel.readline()
    if not line:
        loop.quit()
        return False
    try:
        result = {"result": answer(json.loads(line))}
    except Exception as error:  # The program has to hear of it, or it waits.
        result = {"error": f"{type(error).__name__}: {error}"}
    print(json.dumps(result), flush=True)
    return True


Atspi.init()
listener = Atspi.EventListener.new(on_event)
for kind in ("object:announcement", "object:state-changed:focused", "object:text-changed", "object:text-caret-moved", "object:children-changed", "window:activate"):
    listener.register(kind)
loop = GLib.MainLoop()
GLib.io_add_watch(sys.stdin, GLib.IO_IN | GLib.IO_HUP, on_request)
loop.run()
