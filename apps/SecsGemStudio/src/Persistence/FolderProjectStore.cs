// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Security.Cryptography;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Editing;

namespace Barbatos.SecsGemStudio.Persistence;

/// <summary>Keeps each project as a folder of text files.</summary>
/// <remarks>
/// <para>
/// People keep these folders in git. So a file is written only when what is in it changed, line ends do not
/// count, and a file that somebody laid out in another way stays as they laid it out until it says something
/// else.
/// </para>
/// <para>
/// Each file is written beside its place and then moved there, so none is ever half a file. All of them
/// together are not one step: when the disk is full in the middle, some are new and some are not, and saving
/// again puts that right.
/// </para>
/// </remarks>
internal sealed class FolderProjectStore : IProjectStore
{
    /// <inheritdoc/>
    public async Task<StoredProject> LoadAsync(string location, CancellationToken cancellationToken = default)
    {
        var folder = FullPath(location);
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        foreach (var path in ProjectFiles.Find(folder).ToArray())
        {
            files[path] = await File.ReadAllBytesAsync(InFolder(folder, path), cancellationToken).ConfigureAwait(false);
        }

        var project = new ProjectReader(files).Read();
        var stamp = new FolderStamp(folder);

        foreach (var (path, content) in ProjectWriter.Write(project))
        {
            stamp.Files[path] = new FileStamp(files.TryGetValue(path, out var found) ? Hash(found) : null, Hash(content));
        }

        return new StoredProject(project, stamp);
    }

    /// <inheritdoc/>
    public async Task<ProjectStamp> SaveAsync(
        SimulationProject project,
        string location,
        ProjectStamp? stamp,
        bool overwrite = false,
        CancellationToken cancellationToken = default)
    {
        var folder = FullPath(location);
        var ours = stamp is FolderStamp known && string.Equals(known.Location, folder, PathComparison) ? known : null;
        var files = ProjectWriter.Write(project).ConvertAll(file => (file.Path, file.Content, Hash: Hash(file.Content)));
        var wanted = files.ToDictionary(file => file.Path, file => file.Hash, StringComparer.Ordinal);

        // Where this project was never saved, whatever is there of a project is somebody else's, and all of it
        // would be read as a part of this one. Where it was, a file that is new there is left alone.
        var others = ours is null ? ProjectFiles.Find(folder) : ours.Files.Keys;
        var found = new Dictionary<string, string?>(StringComparer.Ordinal);

        foreach (var path in wanted.Keys.Union(others).ToArray())
        {
            found[path] = await HashOnDiskAsync(InFolder(folder, path), cancellationToken).ConfigureAwait(false);
        }

        if (!overwrite)
        {
            var conflicts = found
                .Where(file => file.Value != wanted.GetValueOrDefault(file.Key) && file.Value != ours?.Files.GetValueOrDefault(file.Key)?.OnDisk)
                .Select(file => file.Key)
                .Order(StringComparer.Ordinal)
                .ToValueList();

            if (conflicts.Count > 0)
            {
                throw new ProjectConflictException(conflicts);
            }
        }

        ours ??= new FolderStamp(folder);

        foreach (var (path, content, hash) in files)
        {
            var onDisk = found[path];

            // As it was read, and meant to say what it says: then how it says it is not for Studio to change.
            var isUntouched = onDisk is not null && ours.Files.GetValueOrDefault(path) == new FileStamp(onDisk, hash);

            if (onDisk != hash && !isUntouched)
            {
                await WriteAsync(InFolder(folder, path), content, cancellationToken).ConfigureAwait(false);
                onDisk = hash;
            }

            ours.Files[path] = new FileStamp(onDisk, hash);
        }

        foreach (var path in found.Keys.Where(path => !wanted.ContainsKey(path)))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (found[path] is not null)
            {
                File.Delete(InFolder(folder, path));
            }

            ours.Files.Remove(path);
        }

        return ours;
    }

    private static StringComparison PathComparison
        => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static string FullPath(string location)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(location);
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(location));
    }

    private static string InFolder(string folder, string path) => Path.Combine(folder, path.Replace('/', Path.DirectorySeparatorChar));

    private static async Task<string?> HashOnDiskAsync(string path, CancellationToken cancellationToken)
        => File.Exists(path) ? Hash(await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false)) : null;

    /// <summary>Stands for what a file says. Git may give the same file another line end on another system.</summary>
    private static string Hash(byte[] content)
        => Convert.ToHexString(SHA256.HashData(content.AsSpan().Contains((byte)'\r') ? Array.FindAll(content, letter => letter != '\r') : content));

    private static async Task WriteAsync(string path, byte[] content, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var beside = $"{path}.{Guid.NewGuid():n}.tmp";

        try
        {
            var file = new FileStream(beside, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 0, FileOptions.Asynchronous);

            await using (file.ConfigureAwait(false))
            {
                await file.WriteAsync(content, cancellationToken).ConfigureAwait(false);
                file.Flush(flushToDisk: true);
            }

            File.Move(beside, path, overwrite: true);
        }
        catch
        {
            File.Delete(beside);
            throw;
        }
    }

    /// <summary>One file, as it was when it was last read or written.</summary>
    /// <param name="OnDisk">What it was, or nothing if there was none.</param>
    /// <param name="Written">What Studio writes for the same.</param>
    private sealed record FileStamp(string? OnDisk, string Written);

    /// <summary>All of them. It is brought up to date with each file, so that a save that stops halfway knows its own.</summary>
    private sealed class FolderStamp(string location) : ProjectStamp
    {
        public override string Location => location;

        public Dictionary<string, FileStamp> Files { get; } = new(StringComparer.Ordinal);
    }
}
