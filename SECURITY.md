# Security

## Report a problem

Please report it privately, and not as an issue: [report a vulnerability](https://github.com/XenoAtom/XenoAtom.UI/security/advisories/new). GitHub shows the report only to the maintainers and to you. When the page does not offer it, open an issue that only asks for a private way, without a word about the problem.

Helpful to know:

- the version of the packages, the system, and whether the app is a Debug or a Release build
- what somebody can do with it, and what they need for it: a file, a text, a program on the same computer
- the smallest app, file or text that shows it

The maintainers answer in the report. A fix comes with an advisory that names you, unless you do not want that.

## Which versions

Fixes go into the newest version on [nuget.org](https://www.nuget.org/packages/XenoAtom.UI/). Older versions get none, so update before you report a problem.

## What belongs here

- **Content from outside** that harms an app: a text, a picture, a font, a file that is dropped, or the clipboard.
- **The endpoint for agents** (`XenoAtom.UI.Mcp`), when somebody other than the user of the computer can reach it, or when it is in a Release build that has not asked for it. Who can use it can do everything in the app, and [the docs](doc/agents.md) say who that is.
- **A secret** such as a password that gets into a picture, a tree, a recording or a message.

A problem in a library that comes with the packages, such as SDL or HarfBuzz, belongs to its own project. Tell us too when an app with XenoAtom.UI can be harmed by it, so that we take the new version. [The list](third-party-notices.txt) has the addresses.
