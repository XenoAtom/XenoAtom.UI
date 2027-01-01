---
title: AI agents
---

# AI agents

A coding agent can see your running app and use it: click, type, take a picture, and find out why something is slow. So it can check its own work.

```json
{
  "mcpServers": {
    "xenoatom-ui": {
      "command": "dnx",
      "args": ["--yes", "XenoAtom.UI.Mcp.Tool"]
    }
  }
}
```

{{ include "tool-before-release.md" }}

This is the configuration of an [MCP](https://modelcontextprotocol.io/) server. Where it goes depends on your agent.

The app needs the package `XenoAtom.UI.Mcp` and one line of code. Both are the same as for [the inspector](inspector.md), and an app from the [template](templates.md) has them.

## Try it

Ask your agent something like this:

> Start the app, add three items to the list, and check with a picture that it still looks right with a light theme and large text.

No app yet? Start the [gallery](templates.md#try-the-gallery) with `dnx XenoAtom.UI.Demo.Gallery -- --agent`, and ask your agent to find a control in it. The sample [Faults](../samples/faults.md) has six faults that it can find.

You can watch: the pointer of the agent moves through your window, with its name beside it.

![A window with a small colored pointer named Claude over a button](../img/shots/agents-light.webp)

## What it can do

| Tool | What it does |
| :--- | :--- |
| `app_list`, `app_start`, `app_stop` | Finds, starts and stops apps |
| `ui_tree`, `ui_find`, `ui_get` | Reads what is there, and where a value comes from |
| `ui_cells` | Reads a table, also the rows and columns that are scrolled away |
| `ui_screenshot` | Takes a picture, or marks what has changed since an earlier one |
| `ui_act`, `ui_input` | Clicks, types and drags |
| `ui_set`, `ui_look` | Tries another value, theme, text size or direction |
| `ui_wait` | Waits until something is there |
| `ui_explain`, `ui_messages` | Says what was slow, and what went wrong |
| `ui_record` | Records the app, also as an animated picture for a pull request |
| `ui_test` | Writes a test from what the agent has just done |

## Without a display

With `offline`, an app runs on a server without a display or a GPU. The agent sees the same pictures. Ask for it if you do not want windows to open while you work.

## Teach it the framework

The repository has a [skill](https://github.com/XenoAtom/XenoAtom.UI/tree/main/skills/xenoatom-ui), a short text that tells an agent how to write a view, test it, and look at the result. Copy the folder to where your agent looks for skills.

The guide is there as plain Markdown too. Give your agent the list of all pages, <https://xenoatom.github.io/ui/llms.txt>, and it reads what it needs.

## Is it safe?

- **Only programs of the same user** can connect. There is no network port.
- **Passwords** are never sent: the agent sees how many characters there are, and pictures are covered.
- **It is for development.** Do not ship an app that lets others in. The warning [`XUI100`](warnings.md) reminds you.

If your app asks something that a person must decide, it can check `IsFromProgram` on the event. It is true for everything an agent does.

## Next step

Your app is tested, by you and by an agent. Now [publish it](publish.md).
