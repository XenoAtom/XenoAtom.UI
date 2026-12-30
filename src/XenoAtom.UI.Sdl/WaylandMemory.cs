// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static XenoAtom.UI.Sdl.WaylandClient;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// Pixels in memory that a program shares with the compositor of Wayland. SDL has no such way: its <c>SDL_GetWindowSurface</c> needs OpenGL there. SDL still owns the windows, their
/// size and their scale, as it does with Vulkan.
/// </summary>
/// <remarks>
/// The events of these objects have a queue of their own, which only the window thread empties. SDL reads the connection for all queues while it waits for events.
/// </remarks>
[SupportedOSPlatform("linux")]
internal sealed unsafe partial class WaylandMemory : IDisposable
{
    // The numbers of the requests in wayland.xml.
    private const uint ShmCreatePool = 0, PoolCreateBuffer = 0, PoolDestroy = 1, BufferDestroy = 0;
    private const uint SurfaceAttach = 1, SurfaceDamage = 2, SurfaceCommit = 6, SurfaceDamageBuffer = 9;
    private const uint Argb8888 = 0, Xrgb8888 = 1;

    // The functions that hear of events. libwayland keeps only the pointer to such a table.
    private static readonly nint* s_registryEvents = CreateTable((nint)(delegate* unmanaged[Cdecl]<uint*, nint, uint, byte*, uint, void>)&OnGlobal, (nint)(delegate* unmanaged[Cdecl]<uint*, nint, uint, void>)&OnGlobalRemoved);
    private static readonly nint* s_bufferEvents = CreateTable((nint)(delegate* unmanaged[Cdecl]<int*, nint, void>)&OnReleased);

    private readonly nint _display;
    private readonly nint _queue;
    private readonly nint _memory;
    private readonly nint _poolType;
    private readonly nint _bufferType;

    /// <summary>Finds what the compositor needs for this. Each one has it.</summary>
    /// <param name="display">The connection of SDL.</param>
    /// <exception cref="PlatformNotSupportedException">The connection does not work.</exception>
    public WaylandMemory(nint display)
    {
        _display = display;
        var library = NativeLibrary.Load(Client);
        var (registryType, memoryType) = (NativeLibrary.GetExport(library, "wl_registry_interface"), NativeLibrary.GetExport(library, "wl_shm_interface"));
        (_poolType, _bufferType) = (NativeLibrary.GetExport(library, "wl_shm_pool_interface"), NativeLibrary.GetExport(library, "wl_buffer_interface"));
        _queue = Check(wl_display_create_queue(display));

        // What is made from the copy belongs to the queue from the beginning.
        var copy = Check(wl_proxy_create_wrapper(display));
        wl_proxy_set_queue(copy, _queue);
        var registry = Check(Send(copy, DisplayGetRegistry, registryType, 1, 0));
        wl_proxy_wrapper_destroy(copy);
        uint name = 0;
        wl_proxy_add_listener(registry, s_registryEvents, &name);
        if (wl_display_roundtrip_queue(display, _queue) >= 0 && name != 0)
        {
            _memory = Bind(registry, name, memoryType, 1);
        }

        wl_proxy_destroy(registry);
        Check(_memory);
    }

    public void Dispose()
    {
        wl_proxy_destroy(_memory);
        wl_event_queue_destroy(_queue);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnGlobal(uint* name, nint registry, uint number, byte* type, uint version)
    {
        if (MemoryMarshal.CreateReadOnlySpanFromNullTerminated(type).SequenceEqual("wl_shm"u8))
        {
            *name = number;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnGlobalRemoved(uint* name, nint registry, uint number)
    {
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnReleased(int* isBusy, nint buffer) => *isBusy = 0;

    /// <summary>The pixels of one window. The compositor reads the last frame, and sometimes the one before, so there are some of them.</summary>
    public sealed class Window : WindowPixels
    {
        // Two are enough for most compositors. A third one is for those that still show one when the next one comes.
        private const int MaxImages = 4;

        private readonly WaylandMemory _owner;
        private readonly nint _surface;
        private readonly bool _isTransparent;
        private readonly bool _hasBufferDamage;

        // Native memory, because libwayland writes into it.
        private readonly Image* _images = (Image*)NativeMemory.AllocZeroed(MaxImages, (nuint)sizeof(Image));
        private int _next;
        private long _frames;
        private bool _isDisposed;

        public Window(WaylandMemory owner, nint surface, bool isTransparent)
        {
            (_owner, _surface, _isTransparent) = (owner, surface, isTransparent);
            _hasBufferDamage = wl_proxy_get_version(surface) >= 4;
        }

        public override Size32 GetSize(Size32 size, out bool hasLostFrame)
        {
            // The history knows itself that another size needs a whole frame.
            hasLostFrame = false;
            return size;
        }

        public override bool TryGet(Size32 size, out WindowImage image)
        {
            // Hears which images the compositor does not need any more.
            wl_display_dispatch_queue_pending(_owner._display, _owner._queue);
            _next = -1;
            for (var i = 0; i < MaxImages; i++)
            {
                ref var candidate = ref _images[i];
                if (candidate.IsBusy != 0)
                {
                    continue;
                }

                if (candidate.Buffer != 0 && candidate.Size != size)
                {
                    Free(ref candidate);
                }

                // The one with the newest frame needs the fewest pixels. A new one comes only when all others are in use.
                if (_next < 0 || candidate.Frame > _images[_next].Frame)
                {
                    _next = i;
                }
            }

            if (_next < 0)
            {
                image = default;
                return false;
            }

            ref var next = ref _images[_next];
            if (next.Buffer == 0)
            {
                Create(ref next, size);
            }

            var age = next.Frame == 0 ? 0 : (int)Math.Min(_frames - next.Frame + 1, int.MaxValue);
            image = new WindowImage((nint)next.Pixels, size.Width * 4, BitmapFormat.Bgra8Srgb, _isTransparent, age);
            return true;
        }

        public override void Show(in PixelArea changes)
        {
            Debug.Assert(_next >= 0);
            ref var image = ref _images[_next];
            Send(_surface, SurfaceAttach, 0, 0, image.Buffer, 0, 0);
            if (changes.IsEverything || !_hasBufferDamage)
            {
                // Larger than each window, and the compositor cuts it.
                Send(_surface, SurfaceDamage, 0, 0, 0, 0, int.MaxValue, int.MaxValue);
            }
            else
            {
                for (var i = 0; i < changes.Count; i++)
                {
                    var rect = changes[i];
                    Send(_surface, SurfaceDamageBuffer, 0, 0, rect.Left, rect.Top, rect.Width, rect.Height);
                }
            }

            Send(_surface, SurfaceCommit, 0, 0);
            wl_display_flush(_owner._display);
            (image.IsBusy, image.Frame) = (1, ++_frames);
        }

        public override void Dispose()
        {
            if (!_isDisposed)
            {
                _isDisposed = true;
                for (var i = 0; i < MaxImages; i++)
                {
                    Free(ref _images[i]);
                }

                NativeMemory.Free(_images);
            }
        }

        private void Create(ref Image image, Size32 size)
        {
            var byteCount = checked(size.Width * 4 * size.Height);
            var file = memfd_create("xenoatom-ui", CloseOnExec);
            if (file < 0)
            {
                throw new OutOfMemoryException("There is no memory for the pixels of a window.");
            }

            try
            {
                // Unlike ftruncate, it says now that there is no memory. Later this would end the program. A signal of the runtime can interrupt it.
                int error;
                while ((error = posix_fallocate(file, 0, byteCount)) == Interrupted)
                {
                }

                void* pixels;
                if (error != 0 || (pixels = mmap(null, (nuint)byteCount, ReadAndWrite, MapShared, file, 0)) == (void*)-1)
                {
                    throw new OutOfMemoryException("There is no memory for the pixels of a window.");
                }

                // The buffer keeps the memory, and the pool is not needed any more.
                var pool = Send(_owner._memory, ShmCreatePool, _owner._poolType, 1, 0, file, byteCount);
                var buffer = pool == 0 ? 0 : Send(pool, PoolCreateBuffer, _owner._bufferType, 1, 0, 0, size.Width, size.Height, size.Width * 4, (nint)(_isTransparent ? Argb8888 : Xrgb8888));
                if (pool != 0)
                {
                    SendLast(pool, PoolDestroy);
                }

                if (buffer == 0)
                {
                    munmap(pixels, (nuint)byteCount);
                    Check(buffer);
                }

                image = new Image { Buffer = buffer, Pixels = pixels, ByteCount = (nuint)byteCount, Size = size };
                wl_proxy_add_listener(buffer, s_bufferEvents, Unsafe.AsPointer(ref image.IsBusy));
            }
            finally
            {
                close(file);
            }
        }

        private static void Free(ref Image image)
        {
            if (image.Buffer != 0)
            {
                SendLast(image.Buffer, BufferDestroy);
                munmap(image.Pixels, image.ByteCount);
                image = default;
            }
        }
    }

    private struct Image
    {
        public nint Buffer;
        public void* Pixels;
        public nuint ByteCount;
        public Size32 Size;

        // The number of the last frame in it, or 0.
        public long Frame;

        // The compositor can read it.
        public int IsBusy;
    }

    private const uint CloseOnExec = 1;
    private const int ReadAndWrite = 3, MapShared = 1, Interrupted = 4;

    [LibraryImport("libc", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int memfd_create(string name, uint flags);

    [LibraryImport("libc")]
    private static partial int posix_fallocate(int file, nint offset, nint length);

    [LibraryImport("libc")]
    private static partial void* mmap(void* address, nuint length, int protection, int flags, int file, nint offset);

    [LibraryImport("libc")]
    private static partial int munmap(void* address, nuint length);

    [LibraryImport("libc")]
    private static partial int close(int file);
}
