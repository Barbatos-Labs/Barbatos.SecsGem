// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;

namespace Barbatos.SecsGem.Carriers;

/// <summary>
/// The host side of carrier management: the six requests, and a method per action worth naming.
/// </summary>
/// <remarks>
/// <para>
/// A host in E87 is the end that decides. It says which carrier is coming and to which port, it answers
/// for a carrier or a slot map the machine could not agree by itself, and it has carriers brought out of
/// the machine's buffer.
/// </para>
/// <para>
/// <strong>A refusal is a result and not an exception.</strong> It has the machine's code and its words in
/// <see cref="CarrierActionResult.Errors"/>. What throws is a reply that says neither yes nor no.
/// </para>
/// <para>
/// This end answers nothing: E87 gives the host no primary to receive, and the machine's own reports are
/// collection events, which belong to the GEM layer. What a carrier or a port is now, a host reads over
/// stream 14 with <c>ObjectServices</c>.
/// </para>
/// </remarks>
public sealed class CarrierHost
{
    private readonly HsmsConnection _connection;
    private uint _dataId;

    /// <summary>Initialises the host side over a connection.</summary>
    /// <param name="connection">The link. This object does not run it; it only uses it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
    public CarrierHost(HsmsConnection connection)
        => _connection = connection ?? throw new ArgumentNullException(nameof(connection));

    /// <summary>Nothing: E87 gives a host no primary to answer.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } = [];

    /// <summary>Sends any carrier action - S3F17, answered by S3F18.</summary>
    /// <param name="request">What to ask for.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the machine answered.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<CarrierActionResult> PerformAsync(
        CarrierActionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        return AskAsync(
            17,
            "CarrierActionRequest",
            CarrierCodec.CarrierActionBody(Interlocked.Increment(ref _dataId), request),
            cancellationToken);
    }

    /// <summary>Tells the machine that a carrier is coming to a port, and has the port held for it.</summary>
    /// <param name="carrierId">Which carrier.</param>
    /// <param name="portId">Which port.</param>
    /// <param name="properties">What is known about it. With a slot map the machine agrees the slots by itself.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the machine answered.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="carrierId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<CarrierActionResult> BindAsync(
        string carrierId,
        byte portId,
        CarrierProperties? properties = null,
        CancellationToken cancellationToken = default)
        => ActAsync(CarrierActions.Bind, carrierId, portId, properties, cancellationToken);

    /// <summary>Tells the machine that a carrier is coming, to whichever port.</summary>
    /// <param name="carrierId">Which carrier.</param>
    /// <param name="properties">What is known about it.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the machine answered.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="carrierId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<CarrierActionResult> NotifyAsync(
        string carrierId,
        CarrierProperties? properties = null,
        CancellationToken cancellationToken = default)
        => ActAsync(CarrierActions.CarrierNotification, carrierId, portId: null, properties, cancellationToken);

    /// <summary>Settles the verification that is waiting, in the carrier's favour.</summary>
    /// <param name="carrierId">Which carrier.</param>
    /// <param name="portId">Which port. Needed when the machine could not read the carrier's name.</param>
    /// <param name="properties">What is known about it.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the machine answered.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="carrierId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<CarrierActionResult> ProceedWithCarrierAsync(
        string carrierId,
        byte? portId = null,
        CarrierProperties? properties = null,
        CancellationToken cancellationToken = default)
        => ActAsync(CarrierActions.ProceedWithCarrier, carrierId, portId, properties, cancellationToken);

    /// <summary>Settles the verification that is waiting against the carrier, which is then to be unloaded.</summary>
    /// <param name="carrierId">Which carrier.</param>
    /// <param name="portId">Which port. Needed when the machine could not read the carrier's name.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the machine answered.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="carrierId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<CarrierActionResult> CancelCarrierAsync(
        string carrierId,
        byte? portId = null,
        CancellationToken cancellationToken = default)
        => ActAsync(CarrierActions.CancelCarrier, carrierId, portId, properties: null, cancellationToken);

    /// <summary>Has a carrier moved from the machine's buffer to a load port.</summary>
    /// <param name="carrierId">Which carrier.</param>
    /// <param name="portId">Which port, or <see langword="null"/> to leave it to the machine.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the machine answered. <see cref="CarrierAcknowledgement.WillBePerformed"/> means that it is waiting its turn.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="carrierId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<CarrierActionResult> CarrierOutAsync(
        string carrierId,
        byte? portId = null,
        CancellationToken cancellationToken = default)
        => ActAsync(CarrierActions.CarrierOut, carrierId, portId, properties: null, cancellationToken);

    /// <summary>Takes back every <c>CarrierOut</c> that has not happened yet - S3F19, answered by S3F20.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the machine answered.</returns>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<CarrierActionResult> CancelAllCarrierOutAsync(CancellationToken cancellationToken = default)
        => AskAsync(19, "CancelAllCarrierOutRequest", body: null, cancellationToken);

    /// <summary>Sends any port action - S3F25, answered by S3F26.</summary>
    /// <param name="request">What to ask for.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the machine answered.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<CarrierActionResult> PerformAsync(
        PortActionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        return AskAsync(25, "PortActionRequest", CarrierCodec.PortActionBody(request), cancellationToken);
    }

    /// <summary>Has a port held for a carrier that is on its way, whichever that is.</summary>
    /// <param name="portId">Which port.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the machine answered.</returns>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<CarrierActionResult> ReserveAtPortAsync(byte portId, CancellationToken cancellationToken = default)
        => PerformAsync(new PortActionRequest { Action = PortActions.ReserveAtPort, PortId = portId }, cancellationToken);

    /// <summary>Gives a held port back.</summary>
    /// <param name="portId">Which port.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the machine answered.</returns>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<CarrierActionResult> CancelReservationAtPortAsync(
        byte portId,
        CancellationToken cancellationToken = default)
        => PerformAsync(new PortActionRequest { Action = PortActions.CancelReservationAtPort, PortId = portId }, cancellationToken);

    /// <summary>Puts a port in service or out of it.</summary>
    /// <param name="portId">Which port.</param>
    /// <param name="inService">Whether it is to be usable.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the machine answered.</returns>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<CarrierActionResult> ChangeServiceStatusAsync(
        byte portId,
        bool inService,
        CancellationToken cancellationToken = default)
        => PerformAsync(
            new PortActionRequest { Action = PortActions.ChangeServiceStatus, PortId = portId, InService = inService },
            cancellationToken);

    /// <summary>Changes who drives some ports, or all of them - S3F27, answered by S3F28.</summary>
    /// <param name="mode">Who is to.</param>
    /// <param name="portIds">Which ports. <strong>None means all of them.</strong></param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the machine answered, with an error for each port that did not change.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="portIds"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<ChangeAccessResult> ChangeAccessAsync(
        PortAccessMode mode,
        IReadOnlyList<byte> portIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(portIds);

        using var reply = await RequestAsync(
            27,
            "ChangeAccess",
            CarrierCodec.ChangeAccessBody(mode, portIds),
            cancellationToken).ConfigureAwait(false);

        return CarrierCodec.TryReadChangeAccessResult(reply.Item) ?? throw Unreadable(28);
    }

    /// <summary>Has a carrier's tag read - S3F29, answered by S3F30.</summary>
    /// <param name="request">Which carrier, and which part.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What it says, or why it was not read.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<CarrierTagReadResult> ReadTagAsync(
        CarrierTagRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var reply = await RequestAsync(
            29,
            "CarrierTagReadRequest",
            CarrierCodec.TagBody(request, data: null),
            cancellationToken).ConfigureAwait(false);

        return CarrierCodec.TryReadTagRead(reply.Item) ?? throw Unreadable(30);
    }

    /// <summary>Has a carrier's tag written - S3F31, answered by S3F32.</summary>
    /// <param name="request">Which carrier, and which part.</param>
    /// <param name="data">What to write - <c>DATA</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the machine answered.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> or <paramref name="data"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<CarrierActionResult> WriteTagAsync(
        CarrierTagRequest request,
        string data,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(data);

        return AskAsync(31, "CarrierTagWriteRequest", CarrierCodec.TagBody(request, data), cancellationToken);
    }

    private ValueTask<CarrierActionResult> ActAsync(
        string action,
        string carrierId,
        byte? portId,
        CarrierProperties? properties,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(carrierId);

        return PerformAsync(
            new CarrierActionRequest { Action = action, CarrierId = carrierId, PortId = portId, Properties = properties },
            cancellationToken);
    }

    private async ValueTask<CarrierActionResult> AskAsync(
        byte function,
        string name,
        SecsItem? body,
        CancellationToken cancellationToken)
    {
        using var reply = await RequestAsync(function, name, body, cancellationToken).ConfigureAwait(false);

        return CarrierCodec.TryReadResult(reply.Item) ?? throw Unreadable(function + 1);
    }

    private async ValueTask<SecsMessage> RequestAsync(
        byte function,
        string name,
        SecsItem? body,
        CancellationToken cancellationToken)
    {
        using var primary = new SecsMessage(3, function, replyExpected: true) { Name = name, Item = body };

        return await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);
    }

    private static SecsException Unreadable(int function)
        => new($"S3F{function} arrived with a body this end could not read.");
}
