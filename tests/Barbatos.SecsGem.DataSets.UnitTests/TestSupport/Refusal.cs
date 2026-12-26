// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.DataSets.UnitTests;

/// <summary>Has the platform refuse to delete a file, in the way each one does.</summary>
internal sealed class Refusal : IDisposable
{
    private readonly string _directory;
    private readonly FileStream? _held;

    private Refusal(string path)
    {
        _directory = Path.GetDirectoryName(path)!;

        if (OperatingSystem.IsWindows())
        {
            // Readable by others, and not deletable by them.
            _held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            IsInForce = true;

            return;
        }

        var probe = Path.Combine(_directory, "probe");
        File.WriteAllText(probe, string.Empty);
        File.SetUnixFileMode(_directory, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        try
        {
            File.Delete(probe);
        }
        catch (UnauthorizedAccessException)
        {
            IsInForce = true;
        }
    }

    public bool IsInForce { get; }

    public static Refusal OfDeleting(string path) => new(path);

    public void Dispose()
    {
        _held?.Dispose();

        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(_directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }
}
