// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Barbatos.SecsGemStudio.Presentation;

namespace Barbatos.SecsGemStudio.Updates;

/// <summary>Asks GitHub which versions of Studio there are, and fetches the installer of one.</summary>
/// <remarks>
/// The repository publishes its packages as well. A release of Studio has a tag that begins with "app-v". Nothing is
/// said about who asks: neither the version that they have nor who they are.
/// </remarks>
/// <param name="client">What the network is used with.</param>
/// <param name="source">Where to ask.</param>
/// <param name="folder">Where a file that was fetched is left.</param>
public sealed partial class StudioReleases(HttpClient client, ReleaseSource source, string folder) : IStudioReleases
{
    // A list is some hundred kilobytes, and an installer some hundred megabytes.
    private const long LongestList = 8 * 1024 * 1024;
    private const long LargestFile = 1024L * 1024 * 1024;

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);
    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    /// <inheritdoc/>
    public async Task<IReadOnlyList<StudioRelease>> ListAsync(CancellationToken cancellationToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        stop.CancelAfter(Patience);

        return await AskAsync(
            async () =>
            {
                using var question = Question(source.List);
                question.Headers.Accept.ParseAdd("application/vnd.github+json");
                using var answer = await client.SendAsync(question, HttpCompletionOption.ResponseHeadersRead, stop.Token);
                answer.EnsureSuccessStatusCode();
                await answer.Content.LoadIntoBufferAsync(LongestList, stop.Token);
                var all = await JsonSerializer.DeserializeAsync<List<GitHubRelease?>>(await answer.Content.ReadAsStreamAsync(stop.Token), Options, stop.Token);
                return (IReadOnlyList<StudioRelease>)[.. (all ?? []).Select(Read).OfType<StudioRelease>().DistinctBy(release => release.Version).OrderByDescending(release => release.Version)];
            },
            cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<string> FetchAsync(ReleaseFile file, IProgress<double> progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(progress);

        if (!source.IsTrusted(file.Address) || !Safe().IsMatch(file.Name) || file.Size is <= 0 or > LargestFile)
        {
            throw new ReleasesException(ReleasesProblem.Refused, $"{file.Name} is nothing to fetch from {file.Address}.");
        }

        var path = Path.Combine(folder, file.Name);

        try
        {
            if (await IsAsync(path, file, cancellationToken))
            {
                progress.Report(1);
                return path;
            }

            // What an earlier version left is of no use to anybody.
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }

            Directory.CreateDirectory(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ReleasesException(ReleasesProblem.Refused, exception.Message, exception);
        }

        return await AskAsync(
            async () =>
            {
                var part = $"{path}.part";
                var hash = await WriteAsync(file, part, progress, cancellationToken);

                if (hash != file.Sha256)
                {
                    File.Delete(part);
                    throw new ReleasesException(ReleasesProblem.NotTheSame, $"{file.Name} should add up to {file.Sha256}, and what came adds up to {hash}.");
                }

                File.Move(part, path, overwrite: true);
                return path;
            },
            cancellationToken);
    }

    /// <summary>Says whether a file is there and is what was published.</summary>
    public static async Task<bool> IsAsync(string path, ReleaseFile file, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);

        if (!File.Exists(path) || new FileInfo(path).Length != file.Size)
        {
            return false;
        }

        await using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellationToken)) == file.Sha256;
    }

    private async Task<string> WriteAsync(ReleaseFile file, string path, IProgress<double> progress, CancellationToken cancellationToken)
    {
        using var question = Question(file.Address);
        using var answer = await client.SendAsync(question, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        answer.EnsureSuccessStatusCode();
        await using var from = await answer.Content.ReadAsStreamAsync(cancellationToken);
        await using var to = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[64 * 1024];
        var written = 0L;
        var told = 0;

        while (true)
        {
            // A line that has died says nothing. Nobody waits for it longer than for a piece of the file.
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            stop.CancelAfter(Patience);

            if (await from.ReadAsync(buffer, stop.Token) is not (> 0 and var read))
            {
                break;
            }

            // Whatever it is, it is not that file, and it need not fill the disk to show it.
            if ((written += read) > file.Size)
            {
                break;
            }

            hash.AppendData(buffer, 0, read);
            await to.WriteAsync(buffer.AsMemory(0, read), cancellationToken);

            if ((int)(100 * written / file.Size) is var percent && percent > told)
            {
                told = percent;
                progress.Report(percent / 100.0);
            }
        }

        return written == file.Size ? Convert.ToHexStringLower(hash.GetHashAndReset()) : $"nothing after {written} of {file.Size} bytes";
    }

    /// <summary>GitHub wants to know what asks. It is told the name of the program.</summary>
    private static HttpRequestMessage Question(Uri address)
    {
        var question = new HttpRequestMessage(HttpMethod.Get, address);
        question.Headers.UserAgent.ParseAdd("SecsGemStudio");
        return question;
    }

    /// <summary>Does something with the network, and says in one way what went wrong.</summary>
    private static async Task<T> AskAsync<T>(Func<Task<T>> ask, CancellationToken cancellationToken)
    {
        try
        {
            return await ask();
        }
        catch (HttpRequestException exception) when (exception.StatusCode is { } status)
        {
            throw new ReleasesException(ReleasesProblem.Refused, status is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests ? "GitHub has been asked too often from here." : exception.Message, exception);
        }
        catch (HttpRequestException exception) when (exception.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded)
        {
            throw new ReleasesException(ReleasesProblem.Refused, exception.Message, exception);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ReleasesException(ReleasesProblem.NotReached, exception.Message, exception);
        }
        catch (Exception exception) when (exception is HttpRequestException or HttpIOException)
        {
            throw new ReleasesException(ReleasesProblem.NotReached, exception.Message, exception);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            throw new ReleasesException(ReleasesProblem.Refused, exception.Message, exception);
        }
    }

    private StudioRelease? Read(GitHubRelease? release)
    {
        if (release is not { Draft: false, Prerelease: false, PublishedAt: { } published }
            || VersionOf(release.TagName) is not { } version
            || !Uri.TryCreate(release.HtmlUrl, UriKind.Absolute, out var page)
            || (page.Scheme != Uri.UriSchemeHttps && !source.IsHere))
        {
            return null;
        }

        return new StudioRelease(version, string.IsNullOrWhiteSpace(release.Name) ? $"SecsGemStudio {version}" : release.Name.Trim(), published, release.Body ?? string.Empty, page)
        {
            Installer = release.Assets?.FirstOrDefault(asset => asset?.Name == $"secsgemstudio-v{version}-setup.exe") is { State: "uploaded", Size: > 0, Name: { } name } asset
                && Digest().Match(asset.Digest ?? string.Empty) is { Success: true } digest
                && Uri.TryCreate(asset.BrowserDownloadUrl, UriKind.Absolute, out var address)
                && source.IsTrusted(address)
                    ? new ReleaseFile(name, address, asset.Size, digest.Groups[1].Value)
                    : null,
        };
    }

    /// <summary>Gets the version of a tag, or null if it is no release of Studio.</summary>
    public static Version? VersionOf(string? tag) => tag is not null && Tag().Match(tag) is { Success: true } found && Version.TryParse(found.Groups[1].Value, out var version) ? version : null;

    [GeneratedRegex(@"^app-v(\d{1,5}\.\d{1,5}\.\d{1,5})\z", RegexOptions.CultureInvariant)]
    private static partial Regex Tag();

    [GeneratedRegex(@"^sha256:([0-9a-f]{64})\z", RegexOptions.CultureInvariant)]
    private static partial Regex Digest();

    [GeneratedRegex(@"^[a-z0-9][a-z0-9.-]{0,80}\.exe\z", RegexOptions.CultureInvariant)]
    private static partial Regex Safe();

    private sealed record GitHubRelease(string? TagName, string? Name, string? Body, string? HtmlUrl, bool Draft, bool Prerelease, DateTimeOffset? PublishedAt, List<GitHubAsset?>? Assets);

    private sealed record GitHubAsset(string? Name, string? State, long Size, string? Digest, [property: JsonPropertyName("browser_download_url")] string? BrowserDownloadUrl);
}
