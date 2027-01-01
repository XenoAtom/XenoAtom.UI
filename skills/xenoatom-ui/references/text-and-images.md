# Text, links, icons and images

## Text

```csharp
new VStack(
    new TextBlock("Backup").Kind(TextKind.Title),
    new TextBlock(() => $"{count.Value} files").Color(ThemeColor.InkSoft),
    new TextBlock(path) { MaxLines = 1, Trimming = TextTrimming.Middle }.MaxWidth(260),
    new TextBlock("Error 0x80070020").IsSelectable(true),
    new Paragraph("Read the ", new ParagraphRun("notes") { Link = notes }, " first, then run ",
        new ParagraphRun("install") { IsCode = true }, ".")).Spacing(8);
```

- **Choose a `TextKind`, not a font size:** `Display`, `Headline`, `Title`, `Heading`, `Subheading` for titles, `BodyLarge`, `Body` (default), `BodySmall` to read, `Label`, `LabelStrong`, `Caption`, `Overline` around controls, `Code`, `Numeric`, `Readout` for code and numbers that change.
- A string becomes a `TextBlock` where a visual is expected: `new Button("Save")`, `.Cell(0, 0, "Name")`.
- A text wraps. `Wrapping` is `Wrap`, `WrapWholeWords` or `NoWrap` (`XenoAtom.Drawing.Text`). `MaxLines` limits it, with `…` at the end or where `Trimming` says: `End`, `Middle`, `None`.
- A text with a function allocates nothing for each change. Format in the function: `() => $"{value.Value:0.0} ms"`. Do not build the string before. A `Func<string>` in a variable needs a lambda too: `new TextBlock(() => getTitle())`.
- `TextAlign` moves the lines in the block, `HorizontalAlignment` the block.
- **Part of a text:** `Spans = [new TextSpan(4, 11) { Color = ThemeColor.AccentInk }]` marks a match: start, length. The text stays as it is.
- **Links:** `new Link("Read more", uri)`, or a run of a `Paragraph`. Only `http`, `https` and `mailto` open. Without an address it raises `Clicked`.
- **Selection** is off. `.IsSelectable(true)` for one text, `new TextSelectionArea(content)` across several.
- Markdown-like documents and logs: skill `xenoatom-ui-data`.

## Icons

```csharp
var delete = new Command("Delete", Delete) { Icon = Icons.Trash };
new HStack(
    new Button(delete),                                      // icon and text
    Button.IconOnly(delete),                                 // icon, and the text as tooltip and name
    new Icon(Icons.Warning).Color(ThemeColor.CautionInk),
    new Icon(FileIcons.Get("holiday.jpg")) { Width = 24, Height = 24 }).Spacing(8);
```

`Icons` has about 170 icons: [icons](icons.md) lists their names.

## Images

```csharp
new Image("photos/alps.jpg")
{
    Name = "The Alps",          // for screen readers. None when it only decorates
    Width = 240,
    Height = 160,               // both reserve the place, so nothing jumps
    Fit = ImageFit.Cover,       // Contain, Cover, Fill
};
```

- The file loads in the background. PNG, JPEG, WebP, GIF, BMP, ICO. A relative path starts at the folder of the app.
- A missing file shows a small icon. `Error` has the reason, `Reload()` reads again.
- From the web: download, then decode off the UI thread:

```csharp
var bytes = await client.GetByteArrayAsync(address);
image.Source = await Task.Run(() => Bitmap.Decode(bytes));
```

- SVG: package `XenoAtom.Drawing.Svg`, `SvgPicture.Load(path)`, then `new PictureImage(file.Picture, area, size)` as `Source`. Load once and share it.

More: <https://xenoatom.github.io/ui/docs/text.md>, <https://xenoatom.github.io/ui/docs/images.md>, <https://xenoatom.github.io/ui/docs/icons.md>

Whole code, in the folder of this skill: `samples/ParagraphSample.cs`.
