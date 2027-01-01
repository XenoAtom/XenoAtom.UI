# Pictures and trees

```csharp
app.Capture().Save("window.png");
app.Find(Role.Button, "Save").Capture().Save("button.png");
app.Capture(new CaptureOptions { Scale = 2, Region = new RectF64(0, 0, 200, 100) }).Save("corner.png");
```

The CPU draws it with the font of the library: the same picture on each computer, without a GPU. Passwords are covered by gray blocks, and a picture with `ShowSecrets = true` shows the field as the user sees it.

The app is dark until you set a theme or `app.System.IsDark = false`.

Look at a changed view in these, at least the first two:

```csharp
foreach (var (name, theme) in new[] { ("dark", Theme.Nocturne), ("light", Theme.Aubade), ("contrast", Theme.Marcato) })
{
    app.Application.Use(theme);
    app.Turn();
    app.Capture().Save($"{name}.png");
}

app.Application.Use(Theme.Aubade with { TextScale = 2 });
app.Turn();
app.Capture().Save("large-text.png");
app.Resize(new SizeF64(480, 360));
app.Capture().Save("small-window.png");
```

See: cut texts, content that does not fill its pane, controls stretched too wide, edges that do not line up, empty lists without a text, a second title.

## The tree as text

```csharp
app.ExpectTree("""
    Window "Counter"
      …
      Button "Click"
    """);
```

A line with only `…` stands for any lines. `Console.WriteLine(app.GetTree())` writes the text for a new test. Prefer trees: a new color does not break them.

## Compare pictures

```csharp
var before = app.Capture();
app.Find(Role.Button, "Save").Hover();
var comparison = BitmapComparison.Compare(before, app.Capture());    // XenoAtom.UI.Inspection
if (!comparison.IsEqual)
{
    comparison.CreateMarkedBitmap()?.Save("difference.png");
}
```

To keep pictures in files use a tool for snapshots, such as Verify.

## A record of a failed test

```xml
<ItemGroup>
  <RuntimeHostConfigurationOption Include="XenoAtom.UI.Testing.RecordFolder" Value="TestRecords" />
</ItemGroup>
```

Then an exception that leaves the `using` of the app writes the last actions, the tree and a picture into this folder.
