---
title: "Windows"
layout: control
---
```csharp
var name = new State<string>("Harbor");
var window = new Window("Another name")
{
    IsModal = true,
    Owner = Application.Current.Windows[0], // It stays above this one
    SizeToContent = true,
};
window.Content = new VStack(
    new TextBox { Name = "Name" }.Text(name),
    new Button("Close").Click(window.Close)).Spacing(12).Margin(16);
Application.Current.Show(window);
```

- A question that must be answered first: [Dialog](dialog.md)
- Something small beside a control: [Popup](popup.md)
- Panes in one window: [Dock view](dock-view.md)
