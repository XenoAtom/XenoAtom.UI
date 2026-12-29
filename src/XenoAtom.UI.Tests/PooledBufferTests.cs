// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class PooledBufferTests
{
    [TestMethod]
    public void Buffer_HasTheLengthThatWasAskedFor()
    {
        using var buffer = new PooledBuffer<double>(5);
        Assert.AreEqual((5, 5), (buffer.Length, buffer.Span.Length));
        buffer.Rent(0);
        Assert.IsTrue(buffer.Span.IsEmpty);
        buffer.RentAtLeast(100);
        Assert.IsGreaterThanOrEqualTo(100, buffer.Length);
    }

    [TestMethod]
    public void Grow_KeepsTheValues()
    {
        using var buffer = new PooledBuffer<char>(3);
        "abc".CopyTo(buffer.Span);
        buffer.Grow(buffer.Span, 1000);
        Assert.IsGreaterThanOrEqualTo(1000, buffer.Length);
        Assert.AreEqual("abc", buffer.Span[..3].ToString());
    }

    [TestMethod]
    public void Dispose_CanBeCalledTwice()
    {
        var buffer = new PooledBuffer<int>(10);
        buffer.Dispose();
        buffer.Dispose();
        Assert.AreEqual(0, buffer.Length);
        using var one = new PooledBuffer<int>(10);
        using var two = new PooledBuffer<int>(10);
        one.Span.Fill(1);
        two.Span.Fill(2);
        Assert.AreEqual(1, one.Span[9], "Each has its own memory.");
    }

    [TestMethod]
    [DoNotParallelize]
    public void AllTypesShareOnePool()
    {
        Use();
        var before = GC.GetAllocatedBytesForCurrentThread();
        Use();
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);

        static void Use()
        {
            using (var doubles = new PooledBuffer<double>(100))
            {
                doubles.Span.Clear();
            }

            using (var characters = new PooledBuffer<char>(400))
            {
                characters.Span.Clear();
            }
        }
    }

    [TestMethod]
    [DoNotParallelize]
    public void LongText_AllocatesOnlyTheFirstTime()
    {
        var text = new string('x', 5000);
        Write(text);
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.AreEqual(5003, Write(text));
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);

        static int Write(string value)
        {
            Text.UIText text = $"{12} {value}";
            var length = text.Characters.Length;
            text.Dispose();
            return length;
        }
    }
}
