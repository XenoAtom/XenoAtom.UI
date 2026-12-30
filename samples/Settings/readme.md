# Settings

An app for settings: a list of pages at the side with a search over everything, and a page for each group of settings. It adds no control to XenoAtom.UI.

```sh
dotnet run --project samples/Settings/Settings.Desktop -- --page practice.network
```

`--folder <folder>` keeps the files somewhere else than in the folder of the user, and `--software` draws with the CPU.

- **Look** and **Gallery** are real: they change this app, and the look with which the [gallery](../Gallery) opens the next time.
- The **practice machine** is only in the memory. It answers slowly, its network asks whether the new address works, and the old one comes back when nobody says so.

| Project | What it has |
| :--- | :--- |
| `Settings.Views` | The model, the pages and the words. It knows no window system, so each app can take it |
| `Settings.Desktop` | The program for Windows, macOS and Linux |
| `../../src/Settings.Tests` | The tests, with a picture of each page in two languages and both skins |

## How it works

- **`ISettingsSource`** says which groups there are, describes each one with a JSON Schema, tells its values and each change of them, and saves edits. `FileSettings` keeps them in files, `PracticeSettings` in memory, and `SeveralSettings` puts sources together.
- **A page** comes from the schema by itself. One by hand derives from `SettingsPage`, calls `Edit("path")` where a field belongs, and adds what it wants, as `Shell/GalleryPage.cs` does.
- **A change counts at once** when the schema says that nothing can go wrong with it (`x-risk` is `None`) and the group has no password. Otherwise there is "Save". Both can be undone, but a password cannot come back. In a field, Ctrl+Z takes back what was written there, and elsewhere the last change.
- **Nothing that somebody has written gets lost:** not when a save fails, somebody else was faster, or the answer does not come.
- **`NeedsPerson`** is for the settings of a system: a program cannot answer the question whether new values work, and a password that is not saved goes away with the keyboard.

## Tasks for a person

These are for somebody who does not know the app, once without a mouse and once without the screen, with a screen reader. Write down where they stop, what they ask, and what they do twice. Do not help before they ask.

1. Make the texts of this app larger, and then as large as before.
2. Find where a machine gets its time zone, and set it to `Europe/Paris`.
3. Take the last change back.
4. The gateway of the network is `192.168.1.254`. First write `192.168.1` and save. What is wrong, and how did you find out?
5. Correct it, save, and keep the new settings.
6. Change the address of the machine, save, and do nothing. What has happened after half a minute?
7. Add `9.9.9.9` as the first name server, before the one that is there.
8. Give the network card `52:54:00:AA:BB:CC` the address `10.0.0.3/24`.
9. Write a server and a password on the page Backup, and close the window. Do not lose what you have written.
10. Switch to Hebrew, and back to English.
