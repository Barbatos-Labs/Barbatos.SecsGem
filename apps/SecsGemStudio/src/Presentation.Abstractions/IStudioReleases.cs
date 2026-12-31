// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Presentation;

/// <summary>A version of Studio that somebody can have.</summary>
/// <param name="Version">Which one.</param>
/// <param name="Title">What it is called where it is published.</param>
/// <param name="Published">When it was published.</param>
/// <param name="Notes">What is new in it, as Markdown.</param>
/// <param name="Page">Where all of it is to be read and fetched by hand.</param>
public sealed record StudioRelease(Version Version, string Title, DateTimeOffset Published, string Notes, Uri Page)
{
    /// <summary>Gets what installs it, or null if there is nothing yet that can be checked before it is started.</summary>
    public ReleaseFile? Installer { get; init; }
}

/// <summary>A file of a release.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Address">Where it is.</param>
/// <param name="Size">How many bytes it has.</param>
/// <param name="Sha256">What its bytes add up to, in 64 lower-case digits.</param>
public sealed record ReleaseFile(string Name, Uri Address, long Size, string Sha256);

/// <summary>Knows which versions of Studio there are, and fetches one.</summary>
public interface IStudioReleases
{
    /// <summary>Asks which versions there are.</summary>
    /// <returns>All that are published, the newest first.</returns>
    /// <exception cref="ReleasesException">Nobody was reached, or the answer cannot be used.</exception>
    Task<IReadOnlyList<StudioRelease>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Fetches a file, unless it is here already, and checks it.</summary>
    /// <param name="file">Which one.</param>
    /// <param name="progress">Is told how much of it is here, from 0 to 1.</param>
    /// <param name="cancellationToken">Stops it.</param>
    /// <returns>Where it is.</returns>
    /// <exception cref="ReleasesException">It could not be fetched, or it is not the file that was published.</exception>
    Task<string> FetchAsync(ReleaseFile file, IProgress<double> progress, CancellationToken cancellationToken);
}

/// <summary>Says why nothing is known of other versions, or why one of them is not here.</summary>
public enum ReleasesProblem
{
    /// <summary>There is no network, or nobody at the other end.</summary>
    NotReached,

    /// <summary>The other end was reached, and has said no or something that Studio does not understand.</summary>
    Refused,

    /// <summary>What came is not what was published.</summary>
    NotTheSame,
}

/// <summary>The versions of Studio could not be asked for, or one of them could not be fetched.</summary>
public sealed class ReleasesException(ReleasesProblem problem, string message, Exception? inner = null) : Exception(message, inner)
{
    /// <summary>Gets what it was.</summary>
    public ReleasesProblem Problem => problem;
}

/// <summary>Puts another version of Studio in the place of this one.</summary>
public interface IStudioInstaller
{
    /// <summary>Gets a value indicating whether that can be done here. A Studio that somebody has unpacked by hand is theirs to replace.</summary>
    bool CanInstall { get; }

    /// <summary>Starts an installer. It closes this Studio, and the new one opens with the same project.</summary>
    /// <param name="installer">Where the installer is.</param>
    /// <param name="file">What it has to be. It is looked at once more, right before it is started.</param>
    /// <param name="project">The project to open afterwards, or null.</param>
    /// <returns>Ends when the installer has, and Studio is still there: with nothing installed.</returns>
    /// <exception cref="ReleasesException">The file is no longer the one that was fetched, or Windows does not start it.</exception>
    Task InstallAsync(string installer, ReleaseFile file, string? project);

    /// <summary>Shows a page in the browser.</summary>
    void ShowPage(Uri page);
}
