---
title: Recipes
---

# Recipes

One question, one piece of code. Copy it, and change the names.

<!-- given:
Window window = null!;
Visual content = new TextBlock("Content"), sidebar = new TextBlock("Side bar");
State<bool> isChanged = new(false), isBusy = new(false);
State<string> name = new("Ada");
sealed record Person(string Name, string City);
BindableList<Person> people = [new("Ada", "London"), new("Linus", "Helsinki")];
ItemSelection<string> selected = new();
Visual list = new TextBlock("List");
Visual CreateRow(State<Person> person) => new TextBlock(() => person.Value.Name);
Task SaveAsync() => Task.CompletedTask;
Task<bool> TrySaveAsync() => Task.FromResult(true);
void Refresh() { }
void Search(string text) { }
void Remove(Person person) { }
Command undo = new("Undo", static () => { });
-->

## Windows

### Ask before closing

```csharp
window.Closing += async e =>
{
    if (isChanged.Value)
    {
        var answer = await Dialog.AskAsync(window, "Save the changes?",
            DialogButton.Save, DialogButton.Discard, DialogButton.Cancel);
        e.IsCanceled = answer == DialogButton.Cancel
            || (answer == DialogButton.Save && !await TrySaveAsync());
    }
};
```

When saving fails, `TrySaveAsync` tells the user and returns `false`, so the window stays open with the text in it. Do not let the exception out: [it would end the app](errors.md).

### Reopen the window where it was

```csharp
new Window("Letters") { PlacementKey = "main" }
```

It needs an [`AppId`](windows.md).

### A dark title bar in a light app

```csharp
var bar = new TitleBar { Subtitle = "Inbox" };
bar.Use(Theme.Nocturne);
window.TitleBar = bar;
```

### Show a mark for unsaved changes in the title

```csharp
window.Title(() => isChanged.Value ? $"● {name.Value}" : name.Value);
```

### Close with Escape

```csharp
window.Commands.Add(new Command("Close", window.RequestClose)
{
    Gesture = new KeyGesture(Key.Escape),
});
```

## Layout

### Center something

```csharp
new Plate(content)
    .HorizontalAlignment(HorizontalAlignment.Center)
    .VerticalAlignment(VerticalAlignment.Center)
```

### Fill the window

```csharp
window.Content = new TextArea { Name = "Notes" }.Stretch();
```

### Push a button to the right

```csharp
new HStack(new Button("Back"), new ZStack().Grow(1), new Button("Next"))
```

### A side bar that can be resized

```csharp
new Splitter(sidebar, content)
```

### A page that is not wider than it should be

```csharp
new ScrollViewer(new VStack(content)
    .MaxWidth(640)
    .HorizontalAlignment(HorizontalAlignment.Center))
```

### Say that there is nothing to show

```csharp
new If(() => people.Count > 0,
    () => new ListView<Person, string>(people, static p => p.Name)
    {
        ItemContent = (person, _) => CreateRow(person),
    },
    static () => new TextBlock("Nobody here yet").Color(ThemeColor.InkSoft))
```

### Let the content fade while it loads

```csharp
content.Opacity(() => isBusy.Value ? .5 : 1);
```

## Buttons and fields

### A button that is off while it works

```csharp
new Button(new Command("Save", SaveAsync))
```

A command with a `Task` does this by itself.

### Turn off a button until a field is filled

```csharp
new Button("Send").IsEnabled(() => name.Value.Length > 0)
```

### Search while the user types, but not for every letter

```csharp
var box = new SearchBox { Name = "Search" };
box.Watch(() => box.Term, term => Search(term));
```

`Term` follows the text after a short delay. `Watch` calls your code for each new value.

### Do something with Enter

```csharp
new TextBox { Name = "New item" }.OnSubmitted(_ => Refresh())
```

In a dialog, the same <kbd>Enter</kbd> also presses the main button. Write `e => { Refresh(); e.IsHandled = true; }` to keep it open.

### Put the focus into a field

```csharp
var field = new TextBox { Name = "Name" };
var edit = new Button("Edit").Click(() => field.Focus());
```

## Lists

### Remove the selected items

```csharp
void RemoveSelected()
{
    foreach (var person in people.Where(p => selected.Contains(p.Name)).ToList())
    {
        people.Remove(person);
    }

    selected.Clear();
}

foreach (var key in new[] { Key.Delete, Key.Backspace })
{
    list.Commands.Add(new Command("Delete", RemoveSelected)
    {
        Gesture = new KeyGesture(key),
        CanExecute = () => !selected.IsEmpty,
    });
}
```

The key "delete" on a Mac is `Key.Backspace`. A command has one gesture, so there are two commands.

### A menu for a row

```csharp
new ListView<Person, string>(people, static p => p.Name)
{
    ItemContent = (person, _) =>
    new TextBlock(() => person.Value.Name).ContextMenu(() =>
    {
        var clicked = person.Value;
        return new Menu(new MenuItem("Remove", () => Remove(clicked)));
    }),
}
```

A list gives its rows to other items while it scrolls. So take the item when the menu opens, not when it is used.

### Change one item

```csharp
people[0] = people[0] with { City = "Paris" };
```

### A list with a search field

See [Filtering, sorting and grouping](filter-and-group.md).

## Messages

### Offer Undo instead of a question

```csharp
Toast.Show(content, "Ada was removed", undo);
```

### Ask for one line of text

See [a dialog with a form](dialogs.md).

### Keep data between two starts

See [App data and settings](app-data.md).

### Copy a text

```csharp
new Button("Copy").Click(async () =>
{
    if (Application.Current.Clipboard is { } clipboard)
    {
        await clipboard.SetTextAsync(name.Value);
    }
})
```

### Open a web page

```csharp
new Link("Read more", new Uri("https://github.com/XenoAtom/XenoAtom.UI"))
```

## Time and other threads

### Do something every second

```csharp
var time = new State<DateTime>(DateTime.Now);
var clock = new UITimer(TimeSpan.FromSeconds(1), () => time.Value = DateTime.Now)
{
    IsRepeating = true,
};
clock.Start();
window.Closed += (_, _) => clock.Stop();
window.Content = new TextBlock(() => $"{time.Value:T}");
```

Stop it when nobody sees the clock any more, or it runs until the app ends.

### Load something when the window opens

```csharp
var page = new AsyncState<string>(
    static cancel => File.ReadAllTextAsync("readme.md", cancel));
```

It starts when something shows it. If the window can close earlier, call `page.Dispose()` in `Closed` to stop it. [Async and background threads](threads.md) has the rest.

### Change a value from another thread

```csharp
var dispatcher = Application.Current.Dispatcher;
await Task.Run(() => dispatcher.Post(() => name.Value = "Grace"));
```

## Next step

You know another framework? [Coming from WPF](from-wpf.md) and the pages after it translate its words.
