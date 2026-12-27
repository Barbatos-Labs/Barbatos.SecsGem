// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;

namespace Barbatos.SecsGem.ProcessDefinitions.UnitTests;

/// <summary>An application that says what it is told to, and keeps what it was asked.</summary>
internal sealed class Application : IPdeLibrary, IPdeExecutor
{
    /// <summary>Gets what this was asked, in order.</summary>
    public ConcurrentQueue<string> Seen { get; } = new();

    /// <summary>Gets or sets what every call throws, if any.</summary>
    public Exception? Failure { get; set; }

    public PdeListing Listing { get; set; } = new();

    public PdeContainer Container { get; set; } = new() { Outcomes = [] };

    public PdePermission Permission { get; set; } = PdePermission.Granted;

    public PdeContainerReport Report { get; set; } = new() { Elements = [] };

    /// <summary>Gets or sets what a container is waited for before it is taken.</summary>
    public Task Arrival { get; set; } = Task.CompletedTask;

    /// <summary>Gets or sets what holds the thread that takes a container, as a library over a slow disk does.</summary>
    public ManualResetEventSlim? Hold { get; set; }

    public IReadOnlyList<PdeOutcome<PdeDeleteStatus>> Deletions { get; set; } = [];

    public PdeResolution Resolution { get; set; } = new();

    public PdeVerificationResult Verification { get; set; } = new() { IsSuccessful = true };

    public ValueTask<PdeListing> ListAsync(PdeQuery query, CancellationToken cancellationToken)
        => Say(
            $"list {string.Join(',', query.Attributes)} where {string.Join(" and ", query.Conditions.Select(static one => $"{one.Attribute} {one.Comparison} {one.Value}"))}",
            Listing);

    public ValueTask<PdeContainer> GetAsync(IReadOnlyList<string> uids, CancellationToken cancellationToken)
        => Say($"get {string.Join(',', uids)}", Container);

    public ValueTask<PdeContainer> GetHeadersAsync(IReadOnlyList<string> uids, CancellationToken cancellationToken)
        => Say($"headers of {string.Join(',', uids)}", Container);

    public ValueTask<PdePermission> AllowAsync(string containerId, ulong size, CancellationToken cancellationToken)
        => Say($"allow {containerId} of {size}", Permission);

    public async ValueTask<PdeContainerReport> TakeAsync(string containerId, CancellationToken cancellationToken)
    {
        Hold?.Wait(cancellationToken);
        await Arrival.WaitAsync(cancellationToken);

        return await Say($"take {containerId}", Report);
    }

    public ValueTask<IReadOnlyList<PdeOutcome<PdeDeleteStatus>>> DeleteAsync(IReadOnlyList<string> uids, CancellationToken cancellationToken)
        => Say($"delete {string.Join(',', uids)}", Deletions);

    public ValueTask<PdeResolution> ResolveAsync(string target, IReadOnlyList<PdeReference> inputMap, CancellationToken cancellationToken)
        => Say($"resolve {target} with {Print(inputMap)}", Resolution);

    public ValueTask<PdeVerificationResult> VerifyAsync(PdeVerifyRequest request, CancellationToken cancellationToken)
        => Say($"verify {request.Verification} {request.Depth} {request.Target} with {Print(request.InputMap)}", Verification);

    private static string Print(IReadOnlyList<PdeReference> map)
        => string.Join(',', map.Select(static one => $"{one.Reference}={one.Resolution}"));

    private ValueTask<T> Say<T>(string asked, T answer)
    {
        Seen.Enqueue(asked);

        return Failure is null ? ValueTask.FromResult(answer) : throw Failure;
    }
}
