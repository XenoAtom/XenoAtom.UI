// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Generators.Analyzers;

namespace XenoAtom.UI.Generators.Tests;

[TestClass]
public sealed class RoutedEventAnalyzerTests
{
    private const string Attribute = "[XenoAtom.UI.Input.RoutedEvent]";

    [TestMethod]
    [DataRow("public event EventHandler<XenoAtom.UI.Input.RoutedEventArgs>? [|Done|];", "it has to be partial.", DisplayName = "Not partial")]
    [DataRow("public static event EventHandler<XenoAtom.UI.Input.RoutedEventArgs>? [|Done|];", "it is static.", DisplayName = "Static")]
    [DataRow("public event EventHandler? [|Done|];", "its type has to be EventHandler<T>, where T is a RoutedEventArgs.", DisplayName = "Old handler")]
    [DataRow("public event Action<int>? [|Done|];", "its type has to be EventHandler<T>, where T is a RoutedEventArgs.", DisplayName = "Another delegate")]
    [DataRow("public event EventHandler<string>? [|Done|];", "its type has to be EventHandler<T>, where T is a RoutedEventArgs.", DisplayName = "Other arguments")]
    public async Task EventThatStaysWithItsVisual_IsReported(string member, string reason)
    {
        var messages = await AnalyzerTest.VerifyAsync(new RoutedEventAnalyzer(), $"public sealed partial class Dial : Visual {{ {Attribute} {member} }}");
        Assert.AreEqual($"The event 'Done' does not go through the tree: {reason}", messages.Single());
    }

    [TestMethod]
    public async Task EventOutsideOfAVisual_IsReported()
    {
        var messages = await AnalyzerTest.VerifyAsync(new RoutedEventAnalyzer(), $"public sealed partial class Model {{ {Attribute} public event EventHandler<XenoAtom.UI.Input.RoutedEventArgs>? [|Done|]; }}");
        Assert.AreEqual("The event 'Done' does not go through the tree: only a visual is in the tree.", messages.Single());
    }

    [TestMethod]
    public async Task OtherEvents_AreFine()
    {
        await AnalyzerTest.VerifyAsync(new RoutedEventAnalyzer(), $"public sealed partial class Dial : Visual {{ public event Action? Plain; {Attribute} public partial event EventHandler<XenoAtom.UI.Input.RoutedEventArgs>? Done; }}");
    }
}
