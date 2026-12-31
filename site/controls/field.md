---
title: "Field"
layout: control
---
```csharp
var (name, port) = (new State<string>(""), new State<int>(5432));
var form = new Form(
    new Field("Name", new TextBox().Text(name)) { IsRequired = true },
    new Field("Port", TextBox.For<int>().Value(port)) { Help = "The server listens here" });
var save = new Button("Save").Primary().Click(() =>
{
    if (form.Check())
    {
        Console.WriteLine($"{name.Value} listens on {port.Value}");
    }
});
```

- Names and values of an object, each with its editor: [Property grid](property-grid.md)
- Controls below a title, without labels of one width: [Group](group.md)
