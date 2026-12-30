// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Testing;

/// <summary>What opens links and files for a <see cref="TestApplication"/>. It only writes them down: nothing opens on the computer.</summary>
public sealed class TestLauncher : IPlatformLauncher
{
    private readonly List<Uri> _links = [];
    private readonly List<FileGrant> _files = [];
    private readonly List<FileGrant> _shown = [];

    internal TestLauncher()
    {
    }

    /// <summary>Gets the links that the application has opened, the first one first.</summary>
    public IReadOnlyList<Uri> Links => _links;

    /// <summary>Gets or sets what the system answers for a link: whether an application was found for it. By default one is found at once.</summary>
    public Func<Uri, ValueTask<bool>> Answer { get; set; } = static _ => new ValueTask<bool>(true);

    /// <summary>Gets the files that the application has opened with another one, the first one first.</summary>
    public IReadOnlyList<FileGrant> Files => _files;

    /// <summary>Gets the files that the application has shown in their folder, the first one first.</summary>
    public IReadOnlyList<FileGrant> ShownFiles => _shown;

    /// <summary>Gets or sets what the system answers for a file: whether an application was found for it. By default one is found at once.</summary>
    public Func<FileGrant, ValueTask<bool>> AnswerForFile { get; set; } = static _ => new ValueTask<bool>(true);

    /// <inheritdoc/>
    public ValueTask<bool> OpenAsync(FileGrant file, CancellationToken cancellationToken = default) => Add(_files, file, cancellationToken);

    /// <inheritdoc/>
    public ValueTask<bool> ShowInFolderAsync(FileGrant file, CancellationToken cancellationToken = default) => Add(_shown, file, cancellationToken);

    /// <inheritdoc/>
    public ValueTask<bool> OpenAsync(Uri link, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(link);
        cancellationToken.ThrowIfCancellationRequested();
        _links.Add(link);
        return Answer(link);
    }

    private ValueTask<bool> Add(List<FileGrant> files, FileGrant file, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);
        cancellationToken.ThrowIfCancellationRequested();
        files.Add(file);
        return AnswerForFile(file);
    }
}
