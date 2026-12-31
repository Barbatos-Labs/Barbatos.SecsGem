// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Barbatos.SecsGemStudio.Presentation;

namespace Barbatos.SecsGemStudio.Updates.UnitTests;

public sealed class StudioReleasesTests : IDisposable
{
    private static readonly byte[] Installer = RandomNumberGenerator.GetBytes(300_000);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"studio-updates-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    /// <summary>The repository has packages as well, and what is not finished is nobody's yet.</summary>
    [Fact(Timeout = 15_000)]
    public async Task OnlyWhatIsPublishedOfStudioIsListed()
    {
        var github = new GitHub().Has(
            GitHub.Release("v9.0.0", Installer),
            GitHub.Release("app-v0.2.0", Installer, body: "It is **new**."),
            GitHub.Release("app-v0.10.0", Installer, name: "  The tenth  "),
            GitHub.Release("app-v0.11.0", Installer, draft: true),
            GitHub.Release("app-v0.12.0", Installer, prerelease: true),
            GitHub.Release("app-v0.13.0-beta", Installer),
            GitHub.Release("app-v0.14", Installer),
            GitHub.Release("the app-v0.15.0", Installer),
            GitHub.Release("app-v0.1.0"));

        var all = await github.Ask().ListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["0.10.0", "0.2.0", "0.1.0"], all.Select(release => release.Version.ToString()));
        Assert.Equal(["The tenth", "SecsGemStudio 0.2.0", "SecsGemStudio 0.1.0"], all.Select(release => release.Title));
        Assert.Equal("It is **new**.", all[1].Notes);
        Assert.Equal(new DateTimeOffset(2027, 1, 15, 8, 30, 0, TimeSpan.Zero), all[1].Published);
        Assert.Equal("https://github.com/Barbatos-Labs/Barbatos.SecsGem/releases/tag/app-v0.2.0", all[1].Page.AbsoluteUri);
        Assert.Equal(
            new ReleaseFile("secsgemstudio-v0.2.0-setup.exe", new Uri($"{GitHub.Files}app-v0.2.0/secsgemstudio-v0.2.0-setup.exe"), Installer.Length, Convert.ToHexStringLower(SHA256.HashData(Installer))),
            all[1].Installer);
        Assert.Null(all[2].Installer);
    }

    /// <summary>GitHub is told what asks and nothing about who does.</summary>
    [Fact(Timeout = 15_000)]
    public async Task NothingIsSaidAboutWhoAsks()
    {
        var github = new GitHub().Has();

        Assert.Empty(await github.Ask().ListAsync(TestContext.Current.CancellationToken));

        var question = Assert.Single(github.Questions);
        Assert.Equal((HttpMethod.Get, "https://api.github.com/repos/Barbatos-Labs/Barbatos.SecsGem/releases?per_page=50"), (question.Method, question.RequestUri!.AbsoluteUri));
        Assert.Null(question.Content);
        Assert.Equal(["Accept: application/vnd.github+json", "User-Agent: SecsGemStudio"], question.Headers.Select(header => $"{header.Key}: {string.Join(' ', header.Value)}").Order(StringComparer.Ordinal));
    }

    /// <summary>What cannot be checked before it is started is not started.</summary>
    [Theory(Timeout = 15_000)]
    [InlineData("no digest", null, null, "uploaded")]
    [InlineData("md5:0123456789abcdef0123456789abcdef", null, null, "uploaded")]
    [InlineData(null, "http://github.com/Barbatos-Labs/Barbatos.SecsGem/releases/download/x.exe", null, "uploaded")]
    [InlineData(null, "https://github.com/Somebody/Else/releases/download/x.exe", null, "uploaded")]
    [InlineData(null, "https://github.com.example.org/Barbatos-Labs/Barbatos.SecsGem/releases/download/x.exe", null, "uploaded")]
    [InlineData(null, "https://github.com/Barbatos-Labs/Barbatos.SecsGem/releases/download/../../../../Somebody/x.exe", null, "uploaded")]
    [InlineData(null, null, null, "starter")]
    public async Task AnInstallerThatCannotBeTrustedIsNone(string? digest, string? address, string? name, string state)
    {
        var github = new GitHub().Has(GitHub.Release("app-v0.2.0", Installer, name, digest: digest, address: address, state: state));

        Assert.Null(Assert.Single(await github.Ask().ListAsync(TestContext.Current.CancellationToken)).Installer);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("{\"message\":\"moved\"}")]
    [InlineData("<html>Sign in to the hotel</html>")]
    [InlineData("[{\"tag_name\":7}]")]
    [InlineData("")]
    public async Task AnAnswerThatIsNoListIsRefused(string text)
    {
        var github = new GitHub().Says(ReleaseSource.GitHub.List.AbsoluteUri, () => GitHub.Text(text));

        Assert.Equal(ReleasesProblem.Refused, (await Assert.ThrowsAsync<ReleasesException>(() => github.Ask().ListAsync(TestContext.Current.CancellationToken))).Problem);
    }

    [Fact(Timeout = 15_000)]
    public async Task ItKnowsWhetherAnybodyWasThere()
    {
        var github = new GitHub();
        github.Says(ReleaseSource.GitHub.List.AbsoluteUri, () => new HttpResponseMessage(HttpStatusCode.Forbidden));
        Assert.Equal(ReleasesProblem.Refused, await Problem());

        github.Says(ReleaseSource.GitHub.List.AbsoluteUri, () => throw new HttpRequestException(HttpRequestError.NameResolutionError, "no such host", new SocketException()));
        Assert.Equal(ReleasesProblem.NotReached, await Problem());

        github.Says(ReleaseSource.GitHub.List.AbsoluteUri, () => throw new TaskCanceledException("too long"));
        Assert.Equal(ReleasesProblem.NotReached, await Problem());

        async Task<ReleasesProblem> Problem() => (await Assert.ThrowsAsync<ReleasesException>(() => github.Ask().ListAsync(TestContext.Current.CancellationToken))).Problem;
    }

    [Fact(Timeout = 15_000)]
    public async Task AFileIsFetchedCheckedAndFetchedOnce()
    {
        var (github, file) = Published();
        List<double> told = [];
        Directory.CreateDirectory(_folder);
        await File.WriteAllTextAsync(Path.Combine(_folder, "secsgemstudio-v0.1.0-setup.exe"), "an old one", TestContext.Current.CancellationToken);

        var path = await github.Ask(_folder).FetchAsync(file, new Told(told), TestContext.Current.CancellationToken);

        Assert.Equal(Path.Combine(_folder, file.Name), path);
        Assert.Equal(Installer, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        Assert.Equal([path], Directory.GetFiles(_folder));
        Assert.Equal(1.0, told[^1]);
        Assert.Equal(told.Order(), told);

        // It is here already, and nobody is asked for it again.
        Assert.Equal(path, await github.Ask(_folder).FetchAsync(file, new Told(told), TestContext.Current.CancellationToken));
        Assert.Single(github.Questions);

        // Somebody has changed it.
        await File.WriteAllBytesAsync(path, new byte[Installer.Length], TestContext.Current.CancellationToken);
        await github.Ask(_folder).FetchAsync(file, new Told(told), TestContext.Current.CancellationToken);
        Assert.Equal(2, github.Questions.Count);
        Assert.Equal(Installer, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("another")]
    [InlineData("shorter")]
    [InlineData("longer")]
    public async Task WhatIsNotThatFileIsThrownAway(string which)
    {
        var (github, file) = Published();
        github.Says(file.Address.AbsoluteUri, () => GitHub.Bytes(which switch
        {
            "another" => [.. Installer[..^1], (byte)(Installer[^1] ^ 1)],
            "shorter" => Installer[..^1],
            _ => [.. Installer, 0],
        }));

        var exception = await Assert.ThrowsAsync<ReleasesException>(() => github.Ask(_folder).FetchAsync(file, new Told([]), TestContext.Current.CancellationToken));

        Assert.Equal(ReleasesProblem.NotTheSame, exception.Problem);
        Assert.Empty(Directory.GetFiles(_folder));
    }

    /// <summary>Whoever sends for ever does not fill the disk of somebody.</summary>
    [Fact(Timeout = 15_000)]
    public async Task MoreThanTheFileHasIsNotRead()
    {
        var (github, file) = Published();
        var endless = new Endless();
        github.Says(file.Address.AbsoluteUri, () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(endless) });

        var exception = await Assert.ThrowsAsync<ReleasesException>(() => github.Ask(_folder).FetchAsync(file, new Told([]), TestContext.Current.CancellationToken));

        Assert.Equal(ReleasesProblem.NotTheSame, exception.Problem);
        Assert.InRange(endless.Read, Installer.Length, Installer.Length + (256 * 1024));
        Assert.Empty(Directory.GetFiles(_folder));
    }

    /// <summary>What somebody asks for is what a list had. Something else is not fetched, however it came here.</summary>
    [Theory(Timeout = 15_000)]
    [InlineData("..\\studio.exe", "https://github.com/Barbatos-Labs/Barbatos.SecsGem/releases/download/a/studio.exe")]
    [InlineData("../studio.exe", "https://github.com/Barbatos-Labs/Barbatos.SecsGem/releases/download/a/studio.exe")]
    [InlineData("studio.bat", "https://github.com/Barbatos-Labs/Barbatos.SecsGem/releases/download/a/studio.bat")]
    [InlineData("studio.exe", "https://example.org/studio.exe")]
    public async Task OnlyAFileOfTheRepositoryIsFetched(string name, string address)
    {
        var github = new GitHub().Says(address, () => GitHub.Bytes(Installer));
        var file = new ReleaseFile(name, new Uri(address), Installer.Length, Convert.ToHexStringLower(SHA256.HashData(Installer)));

        Assert.Equal(ReleasesProblem.Refused, (await Assert.ThrowsAsync<ReleasesException>(() => github.Ask(_folder).FetchAsync(file, new Told([]), TestContext.Current.CancellationToken))).Problem);
        Assert.Empty(github.Questions);
        Assert.False(Directory.Exists(_folder));
    }

    [Fact(Timeout = 15_000)]
    public async Task WhoeverStopsItHasNothingHalf()
    {
        var (github, file) = Published();
        using var stop = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => github.Ask(_folder).FetchAsync(file, new Told([], stop.Cancel), stop.Token));

        Assert.False(File.Exists(Path.Combine(_folder, file.Name)));
        Assert.Equal(Path.Combine(_folder, file.Name), await github.Ask(_folder).FetchAsync(file, new Told([]), TestContext.Current.CancellationToken));
    }

    /// <summary>For a trial there can be another place. It is on this computer, or it is not taken.</summary>
    [Theory]
    [InlineData("http://127.0.0.1:8123/releases.json", true)]
    [InlineData("http://[::1]:8123/releases.json", true)]
    [InlineData("http://localhost:8123/releases.json", false)]
    [InlineData("https://127.0.0.1/releases.json", false)]
    [InlineData("http://10.0.0.1/releases.json", false)]
    [InlineData("https://example.org/releases.json", false)]
    [InlineData("file:///c:/releases.json", false)]
    [InlineData("releases.json", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void AnotherPlaceIsOnThisComputer(string? other, bool isTaken)
    {
        var source = ReleaseSource.From(other);

        Assert.Equal((isTaken, isTaken ? new Uri(other!) : ReleaseSource.GitHub.List), (source.IsHere, source.List));
        Assert.Equal(isTaken, source.IsTrusted(new Uri("http://127.0.0.1:8123/setup.exe")));
        Assert.Equal(!isTaken, source.IsTrusted(new Uri($"{GitHub.Files}app-v0.2.0/setup.exe")));
    }

    private static (GitHub GitHub, ReleaseFile File) Published()
    {
        var file = new ReleaseFile("secsgemstudio-v0.2.0-setup.exe", new Uri($"{GitHub.Files}app-v0.2.0/secsgemstudio-v0.2.0-setup.exe"), Installer.Length, Convert.ToHexStringLower(SHA256.HashData(Installer)));
        return (new GitHub().Says(file.Address.AbsoluteUri, () => GitHub.Bytes(Installer)), file);
    }

    private sealed class Endless : MemoryStream
    {
        public new long Read { get; private set; }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            // Without a limit it would go on until the time of the test is over, or the disk is full.
            cancellationToken.ThrowIfCancellationRequested();
            Read += buffer.Length;
            return Read > 50_000_000 ? throw new InvalidOperationException("It is still reading.") : ValueTask.FromResult(buffer.Length);
        }
    }

    private sealed class Told(List<double> all, Action? then = null) : IProgress<double>
    {
        public void Report(double value)
        {
            all.Add(value);
            then?.Invoke();
        }
    }
}
