# Licenses

An app ships the work of others, and their licenses want their text in it. Copy from `~/.nuget/packages/<id>/<version>/`:

| File | From the package | When |
| :--- | :--- | :--- |
| `third-party-notices.txt` | `xenoatom.ui` | Always |
| `licenses/THIRD-PARTY-NOTICES.txt` | `xenoatom.interop.sdl3` | Always |
| The same | `xenoatom.interop.moltenvk` | On macOS, unless it is left out |
| The same | `xenoatom.interop.accesskit` | With screen readers |
| Its notices | `tint.grammars`, `tint.themes` | With `XenoAtom.UI.Tint` |

- `macos.sh` and `linux.sh` take yours and that of `xenoatom.ui` with `--license`, and add those of SDL, MoltenVK and AccessKit.
- On Windows put them beside the program, in a folder `licenses`.
- Fonts, icons and pictures of your own choice have licenses too.
- An About page that shows them: read the files into a `TextArea` with `IsReadOnly = true`.
