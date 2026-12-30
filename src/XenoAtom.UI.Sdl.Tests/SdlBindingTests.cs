// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// A test with an internal type of the binding as a parameter is internal itself.
[assembly: DiscoverInternals]

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>Compares our small binding with SDL3-CS, which has all of SDL.</summary>
[TestClass]
public sealed class SdlBindingTests
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    private static readonly Type[] s_types = typeof(SDL).GetNestedTypes(All);

    [TestMethod]
    public void Enums_HaveTheNumbersOfSdl()
    {
        var count = 0;
        foreach (var type in s_types.Where(static type => type.IsEnum))
        {
            var other = GetOther(type);
            Assert.AreEqual(Enum.GetUnderlyingType(other), Enum.GetUnderlyingType(type), type.Name);
            foreach (var name in Enum.GetNames(type))
            {
                // SDL3-CS has one event of a window more than the header of SDL, which ends with the change of the HDR state.
                var expected = (type, name) == (typeof(SDL.EventType), "WindowLast") ? "WindowHDRStateChanged" : name;
                Assert.AreEqual(Convert.ToDecimal(Enum.Parse(other, expected)), Convert.ToDecimal(Enum.Parse(type, name)), $"{type.Name}.{name}");
                count++;
            }
        }

        Assert.IsGreaterThan(200, count);
    }

    [TestMethod]
    public void Constants_AreThoseOfSdl()
    {
        foreach (var type in new[] { typeof(SDL.Hints), typeof(SDL.Props) })
        {
            var fields = type.GetFields(All);
            Assert.IsNotEmpty(fields);
            foreach (var field in fields)
            {
                Assert.AreEqual(GetOther(type).GetField(field.Name, All)!.GetValue(null), field.GetValue(null), $"{type.Name}.{field.Name}");
            }
        }
    }

    [TestMethod]
    public void Structures_HaveTheFieldsAtTheSamePlace()
    {
        var count = 0;
        foreach (var type in s_types.Where(static type => type is { IsValueType: true, IsEnum: false }))
        {
            var other = GetOther(type);
            foreach (var field in type.GetFields(All))
            {
                // A boolean is a byte with a property.
                var name = field.Name.StartsWith("_is", StringComparison.Ordinal) ? field.Name[3..] : field.Name;
                Assert.AreEqual(Marshal.OffsetOf(other, name), Marshal.OffsetOf(type, field.Name), $"{type.Name}.{name}");
                count++;
            }
        }

        Assert.IsGreaterThan(80, count);
        Assert.AreEqual(Marshal.SizeOf<SDL3.SDL.Event>(), Unsafe.SizeOf<SDL.Event>());
    }

    [TestMethod]
    public void Functions_HaveTheParametersOfSdl()
    {
        var others = typeof(SDL3.SDL).GetMethods(All);
        var functions = typeof(SDL).GetMethods(All).Where(static method => method.GetCustomAttribute<LibraryImportAttribute>() is not null || method.IsPublic).ToArray();
        Assert.IsGreaterThan(80, functions.Length);
        foreach (var function in functions.Where(static method => method.IsPublic))
        {
            var expected = GetSignature(function);
            var candidates = others.Where(other => other.Name == function.Name).Select(GetSignature).ToArray();
            CollectionAssert.Contains(candidates, expected, function.Name + ": " + string.Join(" | ", candidates));
        }

        static string GetSignature(MethodInfo method)
            => $"{GetName(method.ReturnType)} {method.Name}({string.Join(", ", method.GetParameters().Select(static parameter => GetName(parameter.ParameterType)))})";

        // An array of the other binding is a span here.
        static string GetName(Type type) => type.IsGenericType ? $"{type.Name}<{string.Join(", ", type.GetGenericArguments().Select(GetName))}>".Replace("ReadOnlySpan`1<Rect>", "Rect[]", StringComparison.Ordinal) : type.Name;
    }

    /// <summary>In a process with 32 bits on Windows, the default is another convention, and the stack would be wrong after a call.</summary>
    [TestMethod]
    public void Functions_AreCalledAsInC()
    {
        var imports = typeof(SDL).GetMethods(All).Where(static method => method.GetCustomAttribute<DllImportAttribute>() is not null).ToArray();
        Assert.IsGreaterThan(80, imports.Length);
        foreach (var import in imports)
        {
            CollectionAssert.AreEqual(new[] { typeof(CallConvCdecl) }, import.GetCustomAttribute<UnmanagedCallConvAttribute>()?.CallConvs, import.Name);
        }
    }

    [TestMethod]
    public void Library_HasEachFunction()
    {
        var library = NativeLibrary.Load("SDL3", typeof(SDL).Assembly, null);
        var imports = typeof(SDL).GetMethods(All).Select(static method => method.GetCustomAttribute<DllImportAttribute>()).OfType<DllImportAttribute>().ToArray();
        Assert.IsGreaterThan(80, imports.Length);
        foreach (var import in imports)
        {
            Assert.IsTrue(NativeLibrary.TryGetExport(library, import.EntryPoint!, out _), import.EntryPoint);
        }
    }

    private static Type GetOther(Type type) => typeof(SDL3.SDL).GetNestedType(type.Name, All) ?? throw new AssertFailedException($"SDL3-CS has no {type.Name}.");
}
