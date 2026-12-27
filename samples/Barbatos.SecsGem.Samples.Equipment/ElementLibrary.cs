// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGem.DataSets;
using Barbatos.SecsGem.ProcessDefinitions;

namespace Barbatos.SecsGem.Samples;

/// <summary>
/// The process definition elements a machine has, for stream 19: what they are, and the containers they travel
/// in, which stream 13 moves.
/// </summary>
/// <remarks>
/// <para>
/// Compiled into the host sample as well, whose loopback needs a machine. The peer comes as a function, because
/// it is made after this is.
/// </para>
/// <para>
/// <strong>What a container looks like here is this sample's own.</strong> SEMI E139.1 has an XML schema for
/// it. Here it is one record for each element: identifier, name, type, date, the group it refers to and the
/// body, with a tab between two of them.
/// </para>
/// </remarks>
internal sealed class ElementLibrary(IDataSetStore dataSets, Func<DataSetPeer> dataSetPeer) : IPdeLibrary, IPdeExecutor
{
    /// <summary>The recipe this machine came with. It refers to <see cref="PumpDownGroup"/>.</summary>
    internal const string EtchUid = "5C1B7F0A-0D54-4C3E-9A6B-2F1E8D7C6B5A";

    /// <summary>The step this machine came with. It belongs to <see cref="PumpDownGroup"/>.</summary>
    internal const string PumpDownUid = "0B9E4D21-77F3-4E0C-8C55-1A2B3C4D5E6F";

    /// <summary>The group of the steps that pump down. Any of them will do.</summary>
    internal const string PumpDownGroup = "E1D2C3B4-A596-4877-8695-A4B3C2D1E0F1";

    /// <summary>The recipe a host has for this machine.</summary>
    internal const string OxideUid = "9F8E7D6C-5B4A-4392-8170-6F5E4D3C2B1A";

    /// <summary>What a container of this machine's is called.</summary>
    /// <remarks>
    /// There is one at a time: the next takes the place of the last, so that they do not pile up on the disk. A
    /// machine with several hosts makes a new identifier for each and deletes it once it has been read.
    /// </remarks>
    private const string ContainerId = "2D3C4B5A-6978-4F87-9695-A4B3C2D1E0FF";

    /// <summary>The largest container this machine takes, in bytes.</summary>
    private const ulong LargestContainer = 1_000_000;

    private readonly ConcurrentDictionary<string, Element> _elements = new(StringComparer.OrdinalIgnoreCase)
    {
        [EtchUid] = new(EtchUid, "ETCH-POLY", "recipe", "2025-11-03T08:00:00", PumpDownGroup, "STEP 1: etch 40s"),
        [PumpDownUid] = new(PumpDownUid, "PUMP-DOWN", "step", "2025-11-02T08:00:00", string.Empty, "PUMP 5mT"),
    };

    /// <summary>Makes a container.</summary>
    /// <param name="containerId">What it is called.</param>
    /// <param name="elements">What is in it.</param>
    /// <returns>The data set it is.</returns>
    internal static DataSet Pack(string containerId, params IEnumerable<Element> elements)
        => new() { Name = containerId, Content = DataSetContent.FromRecords(elements.Select(static one => one.Print())) };

    /// <summary>Reads a container.</summary>
    /// <param name="container">The data set it is.</param>
    /// <returns>What is in it.</returns>
    internal static IReadOnlyList<Element> Unpack(DataSet container)
        => [.. Enumerable.Range(0, container.Content.RecordCount).Select(index => Element.Parse(container.Content.GetRecordText(index)))];

    /// <inheritdoc/>
    public ValueTask<PdeListing> ListAsync(PdeQuery query, CancellationToken cancellationToken)
        => ValueTask.FromResult(query.Answer(_elements.Values.OrderBy(static one => one.Name, StringComparer.Ordinal).Select(static one => one.Describe())));

    /// <inheritdoc/>
    public ValueTask<PdeContainer> GetAsync(IReadOnlyList<string> uids, CancellationToken cancellationToken)
        => PackAsync(uids, static one => one, cancellationToken);

    /// <inheritdoc/>
    public ValueTask<PdeContainer> GetHeadersAsync(IReadOnlyList<string> uids, CancellationToken cancellationToken)
        => PackAsync(uids, static one => one with { Body = string.Empty }, cancellationToken);

    /// <inheritdoc/>
    public ValueTask<PdePermission> AllowAsync(string containerId, ulong size, CancellationToken cancellationToken)
        => ValueTask.FromResult(size > LargestContainer
            ? new PdePermission(PdePermissionStatus.ContainerTooLarge, $"At most {LargestContainer} bytes.")
            : PdePermission.Granted);

    /// <inheritdoc/>
    public async ValueTask<PdeContainerReport> TakeAsync(string containerId, CancellationToken cancellationToken)
    {
        var received = await dataSetPeer().ReceiveAsync(containerId, cancellationToken: cancellationToken);

        if (received.DataSet is not { } container)
        {
            throw new InvalidOperationException($"Container {containerId} could not be read: {received.Acknowledgement}.");
        }

        List<PdeReceived> outcomes = [];

        foreach (var element in Unpack(container))
        {
            var verification = Verify(element);

            if (verification is not PdeVerifyStatus.Verified)
            {
                outcomes.Add(new PdeReceived(element.Uid, PdeSendStatus.FailedVerification, verification, "There is no step in it."));
            }
            else if (element.Uid == EtchUid)
            {
                outcomes.Add(new PdeReceived(element.Uid, PdeSendStatus.CannotOverwrite, verification, "It came with the machine."));
            }
            else
            {
                _elements[element.Uid] = element;
                outcomes.Add(new PdeReceived(element.Uid, PdeSendStatus.Taken, verification));
            }
        }

        return new PdeContainerReport { Result = outcomes.TrueForAll(static one => one.Status is PdeSendStatus.Taken) ? (byte)0 : (byte)1, Elements = outcomes };
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<PdeOutcome<PdeDeleteStatus>>> DeleteAsync(IReadOnlyList<string> uids, CancellationToken cancellationToken)
        => ValueTask.FromResult<IReadOnlyList<PdeOutcome<PdeDeleteStatus>>>(
        [
            .. uids.Select(uid => uid is EtchUid or PumpDownUid
                ? new PdeOutcome<PdeDeleteStatus>(uid, PdeDeleteStatus.Locked, "It came with the machine.")
                : new PdeOutcome<PdeDeleteStatus>(uid, _elements.TryRemove(uid, out _) ? PdeDeleteStatus.Deleted : PdeDeleteStatus.NotFound)),
        ]);

    /// <inheritdoc/>
    /// <remarks>What the host said a group stands for goes, and the first member of it otherwise.</remarks>
    public ValueTask<PdeResolution> ResolveAsync(string target, IReadOnlyList<PdeReference> inputMap, CancellationToken cancellationToken)
    {
        if (!_elements.TryGetValue(target, out var element))
        {
            return ValueTask.FromResult(new PdeResolution { Outcomes = [new(target, PdeResolveStatus.NotFound)] });
        }

        if (element.Group.Length == 0)
        {
            return ValueTask.FromResult(new PdeResolution { Outcomes = [new(target, PdeResolveStatus.Resolved)] });
        }

        var member = inputMap.FirstOrDefault(one => one.Reference == element.Group)?.Resolution
            ?? (element.Group == PumpDownGroup ? PumpDownUid : null);

        return ValueTask.FromResult(member is not null && _elements.ContainsKey(member)
            ? new PdeResolution { Map = [new(element.Group, member)], Outcomes = [new(target, PdeResolveStatus.Resolved)] }
            : new PdeResolution { Outcomes = [new(target, PdeResolveStatus.ReferenceNotFound)] });
    }

    /// <inheritdoc/>
    public async ValueTask<PdeVerificationResult> VerifyAsync(PdeVerifyRequest request, CancellationToken cancellationToken)
    {
        var status = _elements.TryGetValue(request.Target, out var element) ? Verify(element) : PdeVerifyStatus.NotFound;

        if (status is PdeVerifyStatus.Verified
            && request.Depth is PdeVerificationDepth.WithReferences
            && !(await ResolveAsync(request.Target, request.InputMap, cancellationToken)).IsSuccessful)
        {
            status = PdeVerifyStatus.ReferenceNotFound;
        }

        return new PdeVerificationResult { IsSuccessful = status is PdeVerifyStatus.Verified, Outcomes = [new(request.Target, status)] };
    }

    private static PdeVerifyStatus Verify(Element element)
        => element.Type != "recipe" || element.Body.StartsWith("STEP", StringComparison.Ordinal) ? PdeVerifyStatus.Verified : PdeVerifyStatus.ContentError;

    private async ValueTask<PdeContainer> PackAsync(IReadOnlyList<string> uids, Func<Element, Element> cut, CancellationToken cancellationToken)
    {
        var found = uids.Where(_elements.ContainsKey).Select(uid => cut(_elements[uid])).ToList();

        if (found.Count > 0)
        {
            // Now the other end can read it.
            await dataSets.SaveAsync(Pack(ContainerId, found), cancellationToken);
        }

        return new PdeContainer
        {
            ContainerId = found.Count > 0 ? ContainerId : null,
            Outcomes = [.. uids.Select(uid => new PdeOutcome<PdeGetStatus>(uid, _elements.ContainsKey(uid) ? PdeGetStatus.Given : PdeGetStatus.NotFound))],
        };
    }

    /// <summary>One element.</summary>
    /// <param name="Uid">What it is.</param>
    /// <param name="Name">What people call it.</param>
    /// <param name="Type">What kind it is.</param>
    /// <param name="CreateDate">When it was made.</param>
    /// <param name="Group">The group it refers to, or nothing.</param>
    /// <param name="Body">What it says.</param>
    internal sealed record Element(string Uid, string Name, string Type, string CreateDate, string Group, string Body)
    {
        internal static Element Parse(string record)
            => record.Split('\t') is [var uid, var name, var type, var date, var group, var body]
                ? new Element(uid, name, type, date, group, body)
                : throw new InvalidDataException("That is not an element.");

        internal string Print() => string.Join('\t', Uid, Name, Type, CreateDate, Group, Body);

        internal PdeDescription Describe()
            => new(Uid, [new(PdeAttribute.Name, Name), new(PdeAttribute.Type, Type), new(PdeAttribute.CreateDate, CreateDate)]);
    }
}
