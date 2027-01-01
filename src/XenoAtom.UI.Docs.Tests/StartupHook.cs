// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using XenoAtom.UI.Docs.Tests;

/// <summary>
/// Compiles methods of the packages in a process that <see cref="MachineCodeTests"/> starts, where the JIT writes the code to the output. .NET calls it before the
/// program, because its variable <c>DOTNET_STARTUP_HOOKS</c> names this assembly. It looks for a class with this name, without a namespace.
/// </summary>
internal static class StartupHook
{
    /// <summary>The variable with the part of the methods, such as <c>0/4</c>.</summary>
    public const string PartVariable = "XAUI_MACHINE_CODE";

    public static void Initialize()
    {
        if (Environment.GetEnvironmentVariable(PartVariable)?.Split('/') is not [var part, var count])
        {
            return;
        }

        var number = 0;
        foreach (var file in Directory.EnumerateFiles(AppContext.BaseDirectory, "XenoAtom.UI*.dll").Order(StringComparer.Ordinal))
        {
            if (Path.GetFileNameWithoutExtension(file) is var name && !name.EndsWith(".Tests", StringComparison.Ordinal) && !name.EndsWith(".Generators", StringComparison.Ordinal))
            {
                foreach (var type in Assembly.Load(name).GetTypes())
                {
                    if (number++ % int.Parse(count, CultureInfo.InvariantCulture) == int.Parse(part, CultureInfo.InvariantCulture))
                    {
                        Compile(type);
                    }
                }
            }
        }

        Compile(typeof(MachineCodeTests.FaultyExample));
        Environment.Exit(0);
    }

    private static void Compile(Type type)
    {
        const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var method in type.GetMethods(All).Concat<MethodBase>(type.GetConstructors(All)))
        {
            if (method.IsAbstract || method.GetMethodBody() is null)
            {
                continue;
            }

            if (!type.ContainsGenericParameters && !method.ContainsGenericParameters)
            {
                RuntimeHelpers.PrepareMethod(method.MethodHandle);
                continue;
            }

            // These stand for all. Whether a field of type T needs an address of its own depends on its size. A few methods want an interface of ours, and stay out.
            foreach (var argument in new[] { typeof(string), typeof(DayOfWeek), typeof(Guid), typeof(Large) })
            {
                try
                {
                    RuntimeTypeHandle[] arguments =
                    [
                        .. type.GetGenericArguments().Concat(method.IsGenericMethod ? method.GetGenericArguments() : [])
                            .Select(parameter => (parameter.BaseType is { ContainsGenericParameters: false } known && known != typeof(object) && known != typeof(ValueType) ? known : argument).TypeHandle),
                    ];
                    RuntimeHelpers.PrepareMethod(method.MethodHandle, arguments);
                }
                catch (Exception exception) when (exception is ArgumentException or TypeLoadException or System.Security.VerificationException or InvalidProgramException)
                {
                    // It allows other types only.
                }
            }
        }
    }

    [InlineArray(40)]
    private struct Large
    {
        private int _first;
    }
}
