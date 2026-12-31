// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Net;

namespace Barbatos.SecsGemStudio.Updates;

/// <summary>Where the versions of Studio are published.</summary>
public sealed record ReleaseSource
{
    /// <summary>What names another place to ask. It is there to try an update, and only a place on this computer is taken.</summary>
    public const string Variable = "SECSGEMSTUDIO_RELEASES";

    private ReleaseSource(Uri list, bool isHere) => (List, IsHere) = (list, isHere);

    /// <summary>Gets the repository on GitHub.</summary>
    public static ReleaseSource GitHub { get; } = new(new Uri("https://api.github.com/repos/Barbatos-Labs/Barbatos.SecsGem/releases?per_page=50"), isHere: false);

    /// <summary>Gets what is asked for the list.</summary>
    public Uri List { get; }

    /// <summary>Gets a value indicating whether it is a place on this computer, for a trial.</summary>
    public bool IsHere { get; }

    /// <summary>Gets the place to ask.</summary>
    /// <param name="other">Another place than GitHub, or null. One that is not on this computer is not taken: whoever could name it would decide what is installed.</param>
    public static ReleaseSource From(string? other)
        => Uri.TryCreate(other, UriKind.Absolute, out var address) && address.Scheme == Uri.UriSchemeHttp && IsThisComputer(address) ? new ReleaseSource(address, isHere: true) : GitHub;

    /// <summary>Says whether a file may be fetched from somewhere: from the repository, or in a trial from this computer.</summary>
    public bool IsTrusted(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return IsHere
            ? address.Scheme == Uri.UriSchemeHttp && IsThisComputer(address)
            : address.Scheme == Uri.UriSchemeHttps && address.Host == "github.com" && address.AbsolutePath.StartsWith("/Barbatos-Labs/Barbatos.SecsGem/releases/download/", StringComparison.Ordinal);
    }

    // By number, and not by a name that somebody could have given another meaning.
    private static bool IsThisComputer(Uri address) => IPAddress.TryParse(address.Host, out var at) && IPAddress.IsLoopback(at);
}
