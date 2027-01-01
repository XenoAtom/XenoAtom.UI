# Settings

An app for settings: a list of pages at the side with a search over everything, and a page for each group of settings. It adds no control to XenoAtom.UI.

```sh
dotnet run --project samples/Settings/Settings.Desktop -- practice.network
```

`--settings-folder <folder>` keeps the files somewhere else than in the folder of the user, and `--renderer software` draws with the CPU. The terminal is free again when the window is open. `--wait` keeps it, and shows what the app writes.

- **Look** and **Gallery** are real: they change this app, and the look with which the [gallery](../Gallery) opens the next time.
- The **practice machine** is only in the memory. It answers slowly, its network asks whether the new address works, and the old one comes back when nobody says so.

| Project | What it has |
| :--- | :--- |
| `Settings.Views` | The model, the pages and the words. It knows no window system, so each app can take it |
| `Settings.Desktop` | The program for Windows, macOS and Linux |
| `../../src/Settings.Tests` | The tests, with a picture of each page in two languages and both skins |

## How it works

- **`ISettingsSource`** says which groups there are, describes each one with a JSON Schema, tells its values and each change of them, and saves edits. `FileSettings` keeps them in files, `PracticeSettings` in memory, and `SeveralSettings` puts sources together.
- **A change of a file is seen** also when the system does not tell of it: a `FileSystemWatcher` can lose one. While somebody can see the window, the files are read again every two seconds, and at once when it comes back into view. Behind other windows no timer runs.
- **A page** comes [from the schema](#the-schema) by itself, or is [written by hand](#a-page-by-hand).
- **A change counts at once** when the schema says that nothing can go wrong with it (`x-risk` is `None`) and the group has no password. Otherwise there is "Save". Both can be undone, but a password cannot come back. In a field, Ctrl+Z takes back what was written there, and elsewhere the last change.
- **Nothing that somebody has written gets lost:** not when a save fails, somebody else was faster, or the answer does not come.
- **`NeedsPerson`** is for the settings of a system: a program cannot answer the question whether new values work, and a password that is not saved goes away with the keyboard.

## The schema

A group is a JSON Schema whose `title` is its name, such as `practice.network`, and whose `properties` are its settings. The shape decides which control a setting gets:

| Shape | Control |
| :--- | :--- |
| `boolean` | `Switch` |
| `integer`, `number` | `NumberBox`, or a `Slider` with `"x-editor": "slider"`, a `minimum` and a `maximum` |
| `string` | `TextBox` |
| `string` with `enum` | `SegmentedControl` for two or three choices, `RadioGroup` when the choices have descriptions, and otherwise, or with `"x-editor": "select"`, a `Select` |
| `string` with `x-secret` | `PasswordBox` |
| `array` of one of these, but of no `boolean` | A row for each value, with buttons for its place |
| `object` with `additionalProperties` | A group of fields for each entry |

`["string", "null"]` as the `type` can have no value. `description`, `default`, `minimum`, `maximum`, `minLength`, `maxLength`, `maxItems` and `maxProperties` mean what they mean everywhere. These words are its own:

| Word | Says |
| :--- | :--- |
| `x-title` | The title of the group for people. A setting has its `title` |
| `x-risk` | What a wrong value can break: `None`, `LosesConnection`, `LosesScreen` or `WeakensSecurity`. Something else is handled with care |
| `x-editor` | `slider` or `select`. Another word counts as none |
| `x-step`, `x-unit` | By how much a key changes a number, and its unit |
| `x-format` | What a text is: `IPAddress`, `IPv4Prefix` … ([TextFormats.cs](Settings.Views/Model/TextFormats.cs) has all). `x-key-format` says the same of the key of an entry |
| `x-enum-descriptions` | An object with a text for each choice |
| `x-secret` | The value is a password, and nobody gets it back |
| `x-belongs-to` | The settings beside a password that it is for. It is asked again when one of them changes |
| `x-replaced-by` | The setting that has taken the place of this one, which is not shown any more |

## A page by hand

```csharp
sealed class DisplayPage(GroupEditor group) : SettingsPage(group)
{
    protected override Visual BuildContent() => new VStack(
        new TextBlock(() => $"The light is at {ReadNumber("brightness")} %"),
        new Form(Edit("scale"), new Group("Light", Edit("brightness")))) { Spacing = 20, HorizontalAlignment = HorizontalAlignment.Stretch };
}

var view = new SettingsView(session, new SettingsViewOptions
{
    Pages = new Dictionary<string, Func<GroupEditor, SettingsPage>> { ["practice.display"] = static group => new DisplayPage(group) },
});
```

- **`Edit("path")`** makes the field of a setting: its label, its control, what helps or is wrong, and the way back to the default. What the page does not name is not shown.
- **`ReadText`, `ReadNumber` and `ReadBoolean`** give the value that counts now: what somebody writes as soon as it is right, and otherwise what is saved. In a function they follow each change.
- [GalleryPage.cs](Settings.Views/Shell/GalleryPage.cs) is a larger one.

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
