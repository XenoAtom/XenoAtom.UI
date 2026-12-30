#!/usr/bin/env python3
"""Another app for the checks of drag and drop: a window without a title, from which the user can drag. The arguments are the place, "files" or "text", and what it gives.

It writes "shown" when the window is there, and "ended <action>" after each drag.
"""
import signal
import sys

import gi

gi.require_version("Gdk", "3.0")
gi.require_version("Gtk", "3.0")
from gi.repository import Gdk, GLib, Gtk  # noqa: E402

x, y, kind, values = int(sys.argv[1]), int(sys.argv[2]), sys.argv[3], sys.argv[4:]
actions = Gdk.DragAction.COPY | Gdk.DragAction.MOVE


def give(widget, context, data, info, time):
    if kind == "files":
        data.set_uris([GLib.filename_to_uri(value, None) for value in values])
    else:
        data.set_text("\n".join(values), -1)


def say(*words):
    print(*words, flush=True)


signal.signal(signal.SIGTERM, signal.SIG_DFL)
window = Gtk.Window(title="drag-source", decorated=False)
window.set_default_size(100, 100)
area = Gtk.EventBox()
area.drag_source_set(Gdk.ModifierType.BUTTON1_MASK, [], actions)
area.drag_source_add_uri_targets() if kind == "files" else area.drag_source_add_text_targets()
area.connect("drag-data-get", give)
area.connect("drag-end", lambda widget, context: say("ended", int(context.get_selected_action())))
window.add(area)
window.connect("map-event", lambda *_: say("shown"))
window.show_all()
window.move(x, y)
Gtk.main()
