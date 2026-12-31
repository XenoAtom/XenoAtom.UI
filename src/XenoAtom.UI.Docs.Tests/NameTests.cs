// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace XenoAtom.UI.Docs.Tests;

/// <summary>
/// The text of the pages names members that exist. Only <c>`Type.Member`</c> can be checked: another word in backticks can be a name of the app in an
/// example, of the system or of .NET.
/// </summary>
[TestClass]
public sealed partial class NameTests
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;

    // The fluent methods, by their name
    private static readonly ILookup<string, MethodInfo> s_extensions = PageCompiler.Types.SelectMany(static types => types)
        .Where(static type => type.IsDefined(typeof(ExtensionAttribute), false))
        .SelectMany(static type => type.GetMethods(BindingFlags.Public | BindingFlags.Static))
        .Where(static method => method.IsDefined(typeof(ExtensionAttribute), false))
        .ToLookup(static method => method.Name);

    public static IEnumerable<string> Pages => Repository.GetPages();

    [TestMethod]
    [DynamicData(nameof(Pages))]
    public void Members_Exist(string path) => CodeTests.Check(GetWrongNames(DocPage.Get(path)));

    [TestMethod]
    public void Members_AreFound()
    {
        var page = new DocPage("a.md", """
            `Window.Title`, `Button.Clicked`, `Button.Primary()`, `Theme.Aubade`, `ListView<T, TKey>.ItemCount` and `Visual.OnRender(context)` exist
            `Window.Titel` does not, and `new Button("a").Primry()` is not looked at
            `Window.Frame.Nothing` has a wrong first member, and [`Theme.Nothing`](b.md) is a link
            `MyApp.Window`, `App.Title` and `Counter.csproj` are not ours
            """.ReplaceLineEndings("\n"));
        Assert.AreEqual("a.md:2: Window.Titel, a.md:3: Window.Frame, a.md:3: Theme.Nothing", string.Join(", ", GetWrongNames(page)));
    }

    private static IEnumerable<string> GetWrongNames(DocPage page)
        => from line in page.Prose
           from code in InlineCode.Matches(line.Text)
           let name = Member.Match(code.Groups["code"].Value)
           where name.Success
           let types = PageCompiler.Types[name.Groups["type"].Value].ToArray()
           where types.Length > 0 && !types.Any(type => HasMember(type, name.Groups["member"].Value))
           select $"{page.Path}:{line.Line}: {name.Groups["type"].Value}.{name.Groups["member"].Value}";

    private static bool HasMember(Type type, string name)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.GetMember(name, All).Any(IsVisible))
            {
                return true;
            }
        }

        return type.GetInterfaces().Any(contract => contract.GetMember(name, All).Length > 0)
            || s_extensions[name].Any(method => IsFor(method.GetParameters()[0].ParameterType, type));
    }

    // What an app can call or override
    private static bool IsVisible(MemberInfo member) => member switch
    {
        MethodBase method => method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly,
        FieldInfo field => field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly,
        PropertyInfo property => property.GetAccessors(nonPublic: true).Any(IsVisible),
        EventInfo change => change.AddMethod is { } add && IsVisible(add),
        Type type => type.IsNestedPublic || type.IsNestedFamily || type.IsNestedFamORAssem,
        _ => false,
    };

    // A fluent method is for a type, for each type that derives from one, or for a generic type
    private static bool IsFor(Type parameter, Type type)
    {
        if (parameter.IsGenericParameter)
        {
            return parameter.GetGenericParameterConstraints().All(constraint => IsFor(constraint, type));
        }

        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.Name == parameter.Name && current.Namespace == parameter.Namespace)
            {
                return true;
            }
        }

        return type.GetInterfaces().Any(contract => contract.Name == parameter.Name);
    }

    [GeneratedRegex("`(?<code>[^`]+)`")]
    private static partial Regex InlineCode { get; }

    [GeneratedRegex(@"^(?<type>[A-Z]\w*)(?:<[^>]*>)?\.(?<member>[A-Z]\w*)")]
    private static partial Regex Member { get; }
}
