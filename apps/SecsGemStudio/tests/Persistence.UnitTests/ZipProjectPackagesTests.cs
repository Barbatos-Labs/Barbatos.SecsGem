// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.IO.Compression;
using System.Text;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Tests;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGemStudio.Persistence.UnitTests;

public sealed class ZipProjectPackagesTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly IProjectPackages _packages = new ServiceCollection().AddStudioPersistence().BuildServiceProvider().GetRequiredService<IProjectPackages>();

    private string Package => _folder["for them/etch-bay.sgspkg"];

    public void Dispose() => _folder.Dispose();

    [Fact(Timeout = 15_000)]
    public async Task WhatIsPackedIsReadAgain()
    {
        await _packages.WriteAsync(LotStart.Project, Package, TestContext.Current.CancellationToken);
        Assert.Equal(LotStart.Project, await _packages.ReadAsync(Package, TestContext.Current.CancellationToken));
        Assert.Equal(["for them/etch-bay.sgspkg"], _folder.Files);
    }

    /// <summary>Whoever gets it learns nothing of the others, and not even that there are any.</summary>
    [Fact(Timeout = 15_000)]
    public async Task NoCustomerIsInIt()
    {
        var project = LotStart.Project with { Customers = [new CustomerProfile { Id = new("borealis"), Name = "Borealis" }] };
        await _packages.WriteAsync(project, Package, TestContext.Current.CancellationToken);

        await using var zip = await ZipFile.OpenReadAsync(Package, TestContext.Current.CancellationToken);
        Assert.Equal(["equipment/etch-01.json", "layout.json", "messages/s1f1.sml", "project.json", "scenarios/lot-start.json"], zip.Entries.Select(entry => entry.FullName).Order(StringComparer.Ordinal));

        foreach (var entry in zip.Entries)
        {
            using var reader = new StreamReader(await entry.OpenAsync(TestContext.Current.CancellationToken));
            Assert.DoesNotContain("borealis", await reader.ReadToEndAsync(TestContext.Current.CancellationToken), StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>So that somebody can see that nothing changed, and git can too.</summary>
    [Fact(Timeout = 15_000)]
    public async Task TheSameProjectIsTheSamePackage()
    {
        await _packages.WriteAsync(LotStart.Project, Package, TestContext.Current.CancellationToken);
        var first = await File.ReadAllBytesAsync(Package, TestContext.Current.CancellationToken);

        // The time in a zip goes by two seconds.
        await Task.Delay(2100, TestContext.Current.CancellationToken);
        await _packages.WriteAsync(LotStart.Project, Package, TestContext.Current.CancellationToken);
        Assert.Equal(first, await File.ReadAllBytesAsync(Package, TestContext.Current.CancellationToken));
    }

    [Fact(Timeout = 15_000)]
    public async Task APackageThatCannotBeWrittenLeavesTheOneThatWasThere()
    {
        await _packages.WriteAsync(LotStart.Project, Package, TestContext.Current.CancellationToken);
        using var stopped = new CancellationTokenSource();
        await stopped.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _packages.WriteAsync(LotStart.Project with { Name = "Another" }, Package, stopped.Token));
        Assert.Equal(LotStart.Project, await _packages.ReadAsync(Package, TestContext.Current.CancellationToken));
        Assert.Equal(["for them/etch-bay.sgspkg"], _folder.Files);
    }

    /// <summary>Somebody packs a folder again with what their computer puts there, or wants to put a file where it does not belong.</summary>
    [Fact(Timeout = 15_000)]
    public async Task WhatIsNoFileOfAProjectIsNotLookedAt()
    {
        await _packages.WriteAsync(LotStart.Project, Package, TestContext.Current.CancellationToken);

        await PackAsync(ZipArchiveMode.Update,
            ("../../outside.json", "{"), ("scenarios/../../outside.json", "{"), ("scenarios\\outside.json", "{"), ("C:/outside.json", "{"),
            ("__MACOSX/._project.json", "?"), ("scenarios/", string.Empty), ("scenarios/notes.txt", "?"), ("traces/last.sgstrace", "?"));

        Assert.Equal(LotStart.Project, await _packages.ReadAsync(Package, TestContext.Current.CancellationToken));
        Assert.Equal(["for them/etch-bay.sgspkg"], _folder.Files);
    }

    [Fact(Timeout = 15_000)]
    public async Task ItSaysWhyItCannotBeRead()
    {
        Directory.CreateDirectory(_folder["for them"]);
        await File.WriteAllTextAsync(Package, "This is no zip.", TestContext.Current.CancellationToken);
        Assert.Contains("etch-bay.sgspkg: It is no package", await WhyAsync(), StringComparison.Ordinal);

        await PackAsync(ZipArchiveMode.Create, ("readme.txt", "Hello"));
        Assert.Contains("project.json: There is none", await WhyAsync(), StringComparison.Ordinal);

        await PackAsync(ZipArchiveMode.Create, ("project.json", "{ \"schemaVersion\": 99 }"));
        Assert.Contains("A newer Studio made it", await WhyAsync(), StringComparison.Ordinal);

        await PackAsync(ZipArchiveMode.Create, ("project.json", "{"), ("project.json", "{"));
        Assert.Contains("two files with the name project.json", await WhyAsync(), StringComparison.Ordinal);

        // A name with which something could be reached that is not in it.
        await _packages.WriteAsync(LotStart.Project, Package, TestContext.Current.CancellationToken);
        await PackAsync(ZipArchiveMode.Update, ("scenarios/...json", "{}"));
        Assert.Contains("scenarios/...json", await WhyAsync(), StringComparison.Ordinal);
    }

    /// <summary>A few kilobytes that become a gigabyte. How long it is said to be is not what is believed.</summary>
    [Fact(Timeout = 30_000)]
    public async Task NobodyFillsTheMemoryWithIt()
    {
        Directory.CreateDirectory(_folder["for them"]);

        await using (var zip = await ZipFile.OpenAsync(Package, ZipArchiveMode.Create, TestContext.Current.CancellationToken))
        {
            await using var entry = await zip.CreateEntry("layout.json").OpenAsync(TestContext.Current.CancellationToken);
            var nothing = new byte[1024 * 1024];

            for (var i = 0; i < 1024; i++)
            {
                await entry.WriteAsync(nothing, TestContext.Current.CancellationToken);
            }
        }

        var allocated = GC.GetTotalAllocatedBytes();
        Assert.Contains("more in it than any project has", await WhyAsync(), StringComparison.Ordinal);
        Assert.InRange(GC.GetTotalAllocatedBytes() - allocated, 0, 400_000_000);

        await PackAsync(ZipArchiveMode.Create, [.. Enumerable.Range(0, 10_001).Select(i => ($"messages/m{i}.sml", string.Empty))]);
        Assert.Contains("more in it than any project has", await WhyAsync(), StringComparison.Ordinal);
    }

    private async Task<string> WhyAsync()
        => (await Assert.ThrowsAsync<ProjectFormatException>(() => _packages.ReadAsync(Package, TestContext.Current.CancellationToken))).Message;

    private async Task PackAsync(ZipArchiveMode mode, params (string Name, string Content)[] files)
    {
        if (mode == ZipArchiveMode.Create)
        {
            File.Delete(Package);
        }

        await using var zip = await ZipFile.OpenAsync(Package, mode, TestContext.Current.CancellationToken);

        foreach (var (name, content) in files)
        {
            await using var entry = await zip.CreateEntry(name).OpenAsync(TestContext.Current.CancellationToken);
            await entry.WriteAsync(Encoding.UTF8.GetBytes(content), TestContext.Current.CancellationToken);
        }
    }
}
