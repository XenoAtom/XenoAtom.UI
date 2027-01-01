---
title: "Settings"
layout: sample
---
## What to try

- Open *Network*, write only a part of an address, and press *Save*.
- Change the address of the machine, save, and do nothing. The old one comes back.
- Search for a word. The results come from all pages.
- Open *Look*, and switch the app to Hebrew. The window turns around.
- Close the window with something that is not saved.

*Look* and *Gallery* are real: they change this app and the [Gallery](gallery.md). The practice machine is only in memory.

## A page from a schema

A group of settings is a JSON Schema. Its shape says which control a setting gets: a choice becomes a list, a number a field with a unit, and `true` or `false` a switch:

<!-- file: samples/Settings/Settings.Views/Sources/Schemas/gallery.json -->
```json
"skin": {
  "title": "Skin", "type": "string", "enum": ["Timbre", "Draft"], "default": "Timbre"
},
"density": {
  "title": "Density", "type": "string",
  "enum": ["Compact", "Regular", "Touch"], "default": "Regular"
},
"textSize": {
  "title": "Size of texts", "type": "integer", "minimum": 50, "maximum": 200,
  "x-step": 10, "x-unit": "%", "default": 100
},
```

## A page by hand

When a page needs more, a class builds it. `Edit` makes the field of a setting with its label, its help and its error. Here a preview stands above the form:

<!-- file: samples/Settings/Settings.Views/Shell/GalleryPage.cs -->
```csharp
protected override Visual BuildContent() => new VStack(
    new ComputedVisual(CreatePreview),
    new Form(
        Edit("theme"), Edit("accent"), Edit("skin"), Edit("density"), Edit("textSize"),
        Edit("speed"), Edit("movesControls"), Edit("motion"), Edit("isRightToLeft")))
```

The preview is a part of the window with a theme and a skin of its own:

<!-- file: samples/Settings/Settings.Views/Shell/GalleryPage.cs -->
```csharp
.Use(theme).Use(ReadText("skin") == "Draft" ? s_draft : Skin.Default);
```

## Where the values are

The views know only an interface. One class keeps the values in files, one plays a machine, and a test has a third one:

<!-- file: samples/Settings/Settings.Views/Model/ISettingsSource.cs -->
```csharp
IAsyncEnumerable<SettingsState> WatchAsync(
    string group, CancellationToken cancellationToken = default);
```

The stream gives the values now, and again after each change, also when another program has made it.

## Read more

- [Forms and validation](../docs/forms.md)
- [App data and settings](../docs/app-data.md)
- [Languages](../docs/languages.md)
