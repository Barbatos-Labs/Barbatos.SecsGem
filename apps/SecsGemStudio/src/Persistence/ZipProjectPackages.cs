// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.IO.Compression;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Editing;

namespace Barbatos.SecsGemStudio.Persistence;

/// <summary>Packs the files of a project into a zip.</summary>
/// <remarks>
/// It may come from anywhere, so nothing of it is ever unpacked onto a disk: what has the name of a file of a
/// project is read into memory, up to a limit, and the rest is not looked at.
/// </remarks>
internal sealed class ZipProjectPackages : IProjectPackages
{
    /// <summary>How many files are read, and how much of them. A scenario with a thousand steps is about half a megabyte.</summary>
    private const int MostFiles = 10_000;
    private const int MostBytes = 64 * 1024 * 1024;

    /// <summary>The first day that a zip can have. With a real one no two packages of one project would be the same.</summary>
    private static readonly DateTimeOffset Always = new(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <inheritdoc/>
    public Task WriteAsync(SimulationProject project, string file, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);

        return WholeFile.WriteAsync(
            Path.GetFullPath(file),
            async (stream, token) =>
            {
                var zip = await ZipArchive.CreateAsync(stream, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: null, token).ConfigureAwait(false);

                await using (zip.ConfigureAwait(false))
                {
                    foreach (var (path, content) in ProjectWriter.Write(project with { Customers = [] }))
                    {
                        var entry = zip.CreateEntry(path);
                        entry.LastWriteTime = Always;
                        var packed = await entry.OpenAsync(token).ConfigureAwait(false);

                        await using (packed.ConfigureAwait(false))
                        {
                            await packed.WriteAsync(content, token).ConfigureAwait(false);
                        }
                    }
                }
            },
            cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<SimulationProject> ReadAsync(string file, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 0, FileOptions.Asynchronous);

        await using (stream.ConfigureAwait(false))
        {
            try
            {
                var zip = await ZipArchive.CreateAsync(stream, ZipArchiveMode.Read, leaveOpen: true, entryNameEncoding: null, cancellationToken).ConfigureAwait(false);

                await using (zip.ConfigureAwait(false))
                {
                    var left = MostBytes;

                    foreach (var entry in zip.Entries.Where(entry => ProjectFiles.IsOne(entry.FullName)))
                    {
                        var content = await ReadAsync(entry, left, cancellationToken).ConfigureAwait(false);
                        left -= content?.Length ?? 0;

                        if (content is null || files.Count == MostFiles)
                        {
                            throw Problem("There is more in it than any project has.");
                        }

                        if (!files.TryAdd(entry.FullName, content))
                        {
                            throw Problem($"It has two files with the name {entry.FullName}.");
                        }
                    }
                }
            }
            catch (InvalidDataException)
            {
                throw Problem("It is no package, or it is damaged.");
            }
        }

        return new ProjectReader(files).Read();

        ProjectFormatException Problem(string message) => new([new FileProblem(Path.GetFileName(file), message)]);
    }

    /// <summary>Reads one file. How long it says it is counts for nothing: a few bytes can become gigabytes.</summary>
    /// <returns>What is in it, or nothing if that is more than it may be.</returns>
    private static async Task<byte[]?> ReadAsync(ZipArchiveEntry entry, int most, CancellationToken cancellationToken)
    {
        using var content = new MemoryStream();
        var buffer = new byte[16 * 1024];
        var packed = await entry.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using (packed.ConfigureAwait(false))
        {
            while (await packed.ReadAsync(buffer, cancellationToken).ConfigureAwait(false) is > 0 and var read)
            {
                if (content.Length + read > most)
                {
                    return null;
                }

                content.Write(buffer, 0, read);
            }
        }

        return content.ToArray();
    }
}
