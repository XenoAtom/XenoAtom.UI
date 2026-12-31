// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Tools say which properties somebody has set. What the constructor of a control sets is its default, and nobody has set it.</summary>
[TestClass]
public sealed class ConstructorDefaultTests
{
    [TestMethod]
    public void NewControl_HasOnlyDefaults()
    {
        var types = typeof(Visual).Assembly.GetExportedTypes()
            .Where(static type => type.IsSubclassOf(typeof(Visual)) && type != typeof(Window) && type is { IsAbstract: false, ContainsGenericParameters: false } && type.GetConstructor([]) is not null)
            .ToArray();
        Assert.IsGreaterThan(20, types.Length);
        var changed = new List<string>();
        foreach (var type in types)
        {
            using var app = new TestApplication(() => new Window("New") { Content = (Visual)Activator.CreateInstance(type)! });
            app.Run(() =>
            {
                foreach (var property in app.Inspector.GetDetails(app.Inspector.GetNode(app.Window.Content!))!.Properties)
                {
                    if (property is { CanSet: true, IsDefault: false })
                    {
                        changed.Add($"{type.Name}.{property.Name} = {property.Value}, and not {property.Default}");
                    }
                }
            });
        }

        Assert.AreEqual("", string.Join("\n", changed));
    }

    [TestMethod]
    public void PropertyList_KnowsTheDefaultOfTheControl()
    {
        using var app = new TestApplication(static () => new Window("New") { Content = new EdgeLayout() });
        app.Run(() =>
        {
            var property = (Property<HorizontalAlignment>)PropertyList.Of(app.Window.Content!).Single(static property => property.Name == nameof(Visual.HorizontalAlignment));
            Assert.AreEqual((HorizontalAlignment.Stretch, nameof(Visual)), (property.Default, property.Group));
        });
    }
}
