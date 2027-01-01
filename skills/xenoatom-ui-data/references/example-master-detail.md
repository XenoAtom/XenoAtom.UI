# A list with the details beside it

Search, selection, a form for the selected item, add, delete with undo, and the empty states.

```csharp
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace People;

public sealed partial class Person
{
    public Guid Id { get; init; } = Guid.NewGuid();       // never used twice, also after a delete and its undo

    [Bindable]
    public partial string Name { get; set; } = "";

    [Bindable]
    public partial string Mail { get; set; } = "";
}

public static class PeopleView
{
    public static Visual Create(BindableList<Person> people)
    {
        var selected = new ItemSelection<Guid>();
        var current = new Computed<Person?>(() => people.FirstOrDefault(p => selected.Contains(p.Id)));
        var search = new SearchBox { Name = "Search" };

        var list = new ListView<Person, Guid>(people, static p => p.Id)
        {
            Name = "People",
            ItemText = static p => p.Name,
            ItemContent = static (person, _) => new VStack(
                new TextBlock(() => person.Value.Name is { Length: > 0 } text ? text : "No name"),
                new TextBlock(() => person.Value.Mail).Kind(TextKind.Caption).Color(ThemeColor.InkSoft)),
            SelectionMode = SelectionMode.One,
            Selection = selected,
            EmptyContent = () => new TextBlock(() => people.Count == 0 ? "Nobody here yet" : "Nobody has this name")
                .Color(ThemeColor.InkSoft),
        }
            .Filter(() =>
            {
                var term = search.Term;
                return p => p.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase);
            })
            .Order(static (a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCulture));
        search.ResultCount(() => list.ItemCount).TotalCount(() => people.Count).Results = list;

        var add = new Command("Add", () =>
        {
            var person = new Person();
            people.Add(person);
            selected.Set(person.Id);
        })
        {
            Icon = Icons.Plus,
            Gesture = KeyGesture.Primary(Key.N),
        };
        var delete = new Command("Delete", () =>
        {
            var person = current.Value!;
            people.Remove(person);
            selected.Clear();
            Toast.Show(list, $"{person.Name} was deleted", new Command("Undo", () => people.Add(person)));
        })
        {
            Icon = Icons.Trash,
            CanExecute = () => current.Value is not null,
        };

        var side = new EdgeLayout()
            .Top(new HStack(search.Grow(1), Button.IconOnly(add)).Spacing(8).Padding(8))
            .Center(list);
        var details = new ComputedVisual(() => current.Value is { } person
            ? new VStack(
                new TextBlock(() => person.Name).Kind(TextKind.Title),
                new Form(
                    new Field("Name", new TextBox().Text(person.Bind.Name).OnCommitted(_ => list.Refresh())) { IsRequired = true },
                    new Field("E-mail", new TextBox().Text(person.Bind.Mail))) { MaxWidth = 420 },
                new Button(delete)).Spacing(16).Padding(24)
            : new TextBlock("Select a person").Color(ThemeColor.InkSoft)
                .HorizontalAlignment(HorizontalAlignment.Center).VerticalAlignment(VerticalAlignment.Center));
        return new Splitter(new Plate(side).MinWidth(200), new Plate(details).MinWidth(300)) { Share = .3 }
            .Commands(add, delete);
    }
}
```

- The selection holds keys, and `current` is a `Computed<T>`: it is `null` by itself when the item goes.
- The `ComputedVisual` reads only `current`. The fields bind to the person, so typing does not create them again, and the row follows each letter.
- Items are a class with `[Bindable]` properties here, because a form edits them. With records, edit a copy and replace the item at Save.
- Filter and order do not follow a property of an item. `list.Refresh()` sorts again, here when the user leaves the field: at each letter the row would jump. An item that is replaced goes to its place by itself.
