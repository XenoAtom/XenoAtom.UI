# A test class

```csharp
using Microsoft.VisualStudio.TestTools.UnitTesting;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

[TestClass]
public class TasksTests
{
    [TestMethod]
    public void Enter_AddsATask()
    {
        var tasks = new BindableList<string> { "Write" };
        using var app = new TestApplication(() => TasksWindow.Create(tasks));
        app.Find(Role.TextBox, "New task").Click();
        app.Type("Read");
        app.PressKey(Key.Enter);
        CollectionAssert.AreEqual(new[] { "Write", "Read" }, tasks.ToArray());
        Assert.IsTrue(app.Exists(Role.Text, "2 tasks"));
    }

    [TestMethod]
    public void Add_IsOff_WithoutAText()
    {
        using var app = new TestApplication(static () => TasksWindow.Create([]));
        Assert.IsFalse(app.Find(Role.Button, "Add").IsEnabled);
        app.Find(Role.TextBox, "New task").Fill("Read");
        Assert.IsTrue(app.Find(Role.Button, "Add").IsEnabled);
    }

    [TestMethod]
    [DataRow(false, 1.0)]
    [DataRow(true, 2.0)]
    public void Window_LooksRight(bool isDark, double textScale)
    {
        using var app = new TestApplication(static () => TasksWindow.Create(["Write", "Read"]));
        app.System.IsDark = isDark;
        app.System.TextScale = textScale;
        app.Capture().Save(Path.Combine(Path.GetTempPath(), $"tasks-{isDark}-{textScale}.png"));
    }

    [TestMethod]
    public void Window_SurvivesRandomUse()
        => TestApplication.Explore(static () => TasksWindow.Create([]), seed: 1, actions: 300);
}

public static class TasksWindow
{
    public static Window Create(BindableList<string> tasks)
    {
        var name = new State<string>("");
        var add = new Command("Add", () =>
        {
            tasks.Add(name.Value);
            name.Value = "";
        })
        {
            CanExecute = () => name.Value != "",
        };
        return new Window("Tasks")
        {
            Width = 400,
            Height = 300,
            Content = new VStack(
                new TextBlock(() => $"{tasks.Count} tasks"),
                new TextBox { Name = "New task" }.Text(name).OnSubmitted(_ => add.Execute()),
                new Button(add).Primary()).Spacing(8).Padding(16),
        };
    }
}
```

The function that creates the window takes the model. So the test sees both sides.

## Its project

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net11.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="MSTest" Version="4.*" />
    <PackageReference Include="XenoAtom.UI.Testing" Version="*" />
    <ProjectReference Include="../Tasks/Tasks.csproj" />
  </ItemGroup>
</Project>
```

`dotnet test` runs it. With `EnableMSTestRunner` it refuses, until a `global.json` has `{ "test": { "runner": "Microsoft.Testing.Platform" } }`.
