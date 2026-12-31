---
title: "Search box"
layout: control
---
```csharp
var trees = new BindableList<string>(["Alder", "Beech", "Birch", "Cherry", "Larch"]);
var search = new SearchBox { Name = "Search trees" };
var list = new ListView<string, string>(trees, static tree => tree,
    static tree => new TextBlock(() => tree.Value)) { Name = "Trees" }.Filter(() =>
    {
        var term = search.Term;
        return tree => tree.Contains(term, StringComparison.CurrentCultureIgnoreCase);
    });
search.Results = list; // The arrow keys go from the field into the list
search.ResultCount(() => list.ItemCount);
```

- The text is a value of a form: [Text box](text-box.md)
- The person takes one of the results as the value: [Combo box](combo-box.md)
- It finds commands: [Command palette](command-palette.md)
