// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using XenoAtom.Graphics;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>A device of Direct3D 11 on the GPU of the windows, with textures that Vulkan can open. It has only the calls that a check needs.</summary>
/// <remarks>The numbers are the places of the methods in the interfaces of Windows, as in <c>d3d11_1.h</c> and <c>dxgi1_2.h</c>.</remarks>
[SupportedOSPlatform("windows")]
internal sealed unsafe partial class Direct3D : IDisposable
{
    private const int NotFound = unchecked((int)0x887A0002);

    private void* _device;
    private void* _context;
    private void* _query;

    /// <param name="luid">The number of the GPU that the windows use.</param>
    public Direct3D(ulong luid)
    {
        void* factory = null;
        void* adapter = null;
        try
        {
            var factoryId = new Guid("770aae78-f26f-4dba-a829-253c83d1b387"); // IDXGIFactory1
            Check(CreateDXGIFactory1(&factoryId, &factory), "CreateDXGIFactory1");
            for (var i = 0u; ; i++)
            {
                void* next;
                var result = ((delegate* unmanaged<void*, uint, void**, int>)Method(factory, 12))(factory, i, &next);
                if (result == NotFound)
                {
                    throw new CheckFailedException($"Direct3D does not know the GPU {luid:X} of the window.");
                }

                Check(result, "EnumAdapters1");
                AdapterDescription description;
                var hasDescription = ((delegate* unmanaged<void*, AdapterDescription*, int>)Method(next, 10))(next, &description);
                if (hasDescription >= 0 && description.Luid == luid)
                {
                    adapter = next;
                    break;
                }

                Release(ref next);
            }

            // An adapter is given, so the kind of the driver is unknown (0). 0x20 allows BGRA.
            void* device;
            void* context;
            Check(D3D11CreateDevice(adapter, 0, 0, 0x20, null, 0, 7, &device, null, &context), "D3D11CreateDevice");
            _device = device;
            _context = context;

            // D3D11_QUERY_EVENT, which tells when the GPU has come to it
            var queryDescription = 0ul;
            void* query;
            Check(((delegate* unmanaged<void*, ulong*, void**, int>)Method(device, 24))(device, &queryDescription, &query), "CreateQuery");
            _query = query;
        }
        catch
        {
            Dispose();
            throw;
        }
        finally
        {
            Release(ref adapter);
            Release(ref factory);
        }
    }

    /// <summary>Makes a texture, a view of it to draw into, and a handle for another device. Any thread can call it.</summary>
    public (nint Texture, nint Target, nint Handle) CreateTexture(Size32 size)
    {
        var description = new TextureData
        {
            Width = (uint)size.Width,
            Height = (uint)size.Height,
            MipLevels = 1,
            ArraySize = 1,
            Format = 87, // DXGI_FORMAT_B8G8R8A8_UNORM
            SampleCount = 1,
            BindFlags = 0x20 | 0x8, // To draw into, and for shaders
            MiscFlags = 0x2 | 0x800, // D3D11_RESOURCE_MISC_SHARED and _NTHANDLE
        };
        void* texture = null;
        void* target = null;
        void* resource = null;
        try
        {
            Check(((delegate* unmanaged<void*, TextureData*, void*, void**, int>)Method(_device, 5))(_device, &description, null, &texture), "CreateTexture2D");
            Check(((delegate* unmanaged<void*, void*, void*, void**, int>)Method(_device, 9))(_device, texture, null, &target), "CreateRenderTargetView");
            var resourceId = new Guid("30961379-4609-4a41-998e-54fe567ee0c1"); // IDXGIResource1
            Check(((delegate* unmanaged<void*, Guid*, void**, int>)Method(texture, 0))(texture, &resourceId, &resource), "IDXGIResource1");

            // To read and to write
            nint handle;
            Check(((delegate* unmanaged<void*, void*, uint, char*, nint*, int>)Method(resource, 13))(resource, null, 0x80000001, null, &handle), "CreateSharedHandle");
            var result = ((nint)texture, (nint)target, handle);
            texture = target = null;
            return result;
        }
        finally
        {
            Release(ref resource);
            Release(ref target);
            Release(ref texture);
        }
    }

    /// <summary>Fills a texture, and waits until the GPU has done it. One thread calls it.</summary>
    public void Fill(nint target, (int Red, int Green, int Blue) color)
    {
        var values = stackalloc float[] { color.Red / 255f, color.Green / 255f, color.Blue / 255f, 1 };
        ((delegate* unmanaged<void*, void*, float*, void>)Method(_context, 50))(_context, (void*)target, values); // ClearRenderTargetView
        ((delegate* unmanaged<void*, void*, void>)Method(_context, 28))(_context, _query); // End
        ((delegate* unmanaged<void*, void>)Method(_context, 111))(_context); // Flush
        int isDone;
        int result;
        while ((result = ((delegate* unmanaged<void*, void*, void*, uint, uint, int>)Method(_context, 29))(_context, _query, &isDone, sizeof(int), 0)) == 1) // GetData
        {
            Thread.Sleep(0);
        }

        Check(result, "GetData");
    }

    public static void Close((nint Texture, nint Target, nint Handle) texture)
    {
        CloseHandle(texture.Handle);
        var target = (void*)texture.Target;
        var resource = (void*)texture.Texture;
        Release(ref target);
        Release(ref resource);
    }

    public void Dispose()
    {
        Release(ref _query);
        Release(ref _context);
        Release(ref _device);
    }

    private static void* Method(void* instance, int index) => (*(void***)instance)[index];

    private static void Release(ref void* instance)
    {
        if (instance is not null)
        {
            ((delegate* unmanaged<void*, uint>)Method(instance, 2))(instance);
            instance = null;
        }
    }

    private static void Check(int result, string call)
    {
        if (result < 0)
        {
            throw new CheckFailedException($"{call} of Direct3D has failed: 0x{result:X8}");
        }
    }

    [LibraryImport("dxgi")]
    private static partial int CreateDXGIFactory1(Guid* id, void** factory);

    [LibraryImport("d3d11")]
    private static partial int D3D11CreateDevice(void* adapter, uint driverType, nint software, uint flags, uint* levels, uint levelCount, uint sdkVersion, void** device, uint* level, void** context);

    [LibraryImport("kernel32")]
    private static partial int CloseHandle(nint handle);

    private struct AdapterDescription
    {
        public fixed char Name[128];
        public fixed uint Numbers[4];
        public fixed ulong Memory[3];
        public ulong Luid;
        public uint Flags;
    }

    private struct TextureData
    {
        public uint Width;
        public uint Height;
        public uint MipLevels;
        public uint ArraySize;
        public uint Format;
        public uint SampleCount;
        public uint SampleQuality;
        public uint Usage;
        public uint BindFlags;
        public uint CpuAccessFlags;
        public uint MiscFlags;
    }
}
