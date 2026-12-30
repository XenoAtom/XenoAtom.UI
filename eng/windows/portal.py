#!/usr/bin/env python3
"""Plays the portal of a desktop with a pipette, for the check "pipette" of real windows. The argument is its name on the bus.

The first question gets a color, before the answer to the call. The second one is canceled, and the later ones wait until the app closes them.
It writes "ready" when it is there, and "closed" when the app has closed a question.
"""
import signal
import sys

import gi

gi.require_version("Gio", "2.0")
from gi.repository import Gio, GLib  # noqa: E402

XML = """
<node>
  <interface name="org.freedesktop.portal.Screenshot">
    <method name="PickColor"><arg type="s" direction="in"/><arg type="a{sv}" direction="in"/><arg type="o" direction="out"/></method>
    <property name="version" type="u" access="read"/>
  </interface>
  <interface name="org.freedesktop.portal.Request">
    <method name="Close"/>
    <signal name="Response"><arg type="u"/><arg type="a{sv}"/></signal>
  </interface>
</node>
"""
screenshot, request = Gio.DBusNodeInfo.new_for_xml(XML).interfaces
questions = 0


def say(*words):
    print(*words, flush=True)


def pick(connection, sender, path, interface, method, parameters, invocation):
    global questions
    questions += 1
    parent, options = parameters.unpack()
    place = "/org/freedesktop/portal/desktop/request/%s/%s" % (sender[1:].replace(".", "_"), options["handle_token"])

    def respond(code, results):
        connection.emit_signal(sender, place, "org.freedesktop.portal.Request", "Response", GLib.Variant("(ua{sv})", (code, results)))

    if questions == 1:
        respond(0, {"color": GLib.Variant("(ddd)", (75 / 255, 182 / 255, 1.0))})
    if questions >= 3:
        def close(*_):
            say("closed")
            _[-1].return_value(None)

        connection.register_object(place, request, close, None, None)
    invocation.return_value(GLib.Variant("(o)", (place,)))
    if questions == 2:
        respond(1, {})


def show(connection, name):
    connection.register_object("/org/freedesktop/portal/desktop", screenshot, pick, lambda *_: GLib.Variant("u", 2), None)


signal.signal(signal.SIGTERM, signal.SIG_DFL)
Gio.bus_own_name(Gio.BusType.SESSION, sys.argv[1], Gio.BusNameOwnerFlags.NONE, show, lambda *_: say("ready"), lambda *_: sys.exit("no bus"))
GLib.MainLoop().run()
