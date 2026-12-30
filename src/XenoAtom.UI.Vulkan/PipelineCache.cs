// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Graphics;

namespace XenoAtom.UI.Vulkan;

/// <summary>
/// The file with what the driver has compiled in earlier runs. It only makes the start faster, so an error of the disk is ignored.
/// </summary>
/// <remarks>
/// There is one file for each application, and nobody has to remove an old one: after another version of the driver or another GPU it is written again. What
/// an older version of the application has compiled stays in it, so it starts anew when it is too large.
/// </remarks>
/// <param name="path">The full path of the file.</param>
internal sealed class PipelineCache(string path)
{
    // A small application has 8 MB.
    private const long MaxSize = 64 << 20;

    // The size of what the device has taken from the file, or what was written since.
    private int _size;

    /// <summary>Reads the file. The device checks whether it is right for its driver.</summary>
    /// <returns>The data, or nothing.</returns>
    public byte[] Load()
    {
        try
        {
            return new FileInfo(path).Length <= MaxSize ? File.ReadAllBytes(path) : [];
        }
        catch (Exception exception) when (IsOfDisk(exception))
        {
            return [];
        }
    }

    /// <summary>
    /// Looks at what a new device has taken. It takes nothing of a file that is damaged or was made by another driver, and then the file has to be written again.
    /// </summary>
    public void OnCreated(GraphicsDevice device) => OnCreated(device.GetPipelineCacheData().Length);

    internal void OnCreated(int size) => _size = size;

    /// <summary>Writes the file when the device has compiled something new.</summary>
    public void Save(GraphicsDevice device)
    {
        try
        {
            Save(device.GetPipelineCacheData());
        }
        catch (GraphicsException)
        {
            // The device is lost. The next run compiles again.
        }
    }

    internal void Save(byte[] data)
    {
        // The data of the same pipelines is as long as before.
        if (data.Length <= _size)
        {
            return;
        }

        // Another instance of the application can read or write it at the same time, so it only sees whole files.
        var temporary = $"{path}.{Environment.ProcessId}.tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(temporary, data);
            File.Move(temporary, path, overwrite: true);
            _size = data.Length;
        }
        catch (Exception exception) when (IsOfDisk(exception))
        {
            Delete(temporary);
        }
    }

    private static void Delete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception exception) when (IsOfDisk(exception))
        {
            // The next run of this process number writes it again.
        }
    }

    private static bool IsOfDisk(Exception exception) => exception is IOException or UnauthorizedAccessException;
}
