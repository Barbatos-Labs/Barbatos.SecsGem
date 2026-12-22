// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Carriers;

/// <summary>
/// The answer to every request of E87 - <c>CAACK</c>.
/// </summary>
/// <remarks>
/// Two of the seven say yes: <see cref="Performed"/>, and <see cref="WillBePerformed"/>, which a machine
/// answers when something has to move first. What was wrong is in the errors beside it.
/// </remarks>
public enum CarrierAcknowledgement : byte
{
    /// <summary>It has been done.</summary>
    Performed = 0,

    /// <summary>Refused: not a command this end knows.</summary>
    InvalidCommand = 1,

    /// <summary>Refused: not from the state things are in.</summary>
    CannotPerformNow = 2,

    /// <summary>Refused: something the request says is wrong, or missing.</summary>
    InvalidData = 3,

    /// <summary>It will be done, and an event will say when.</summary>
    WillBePerformed = 4,

    /// <summary>Refused: a port or a carrier it needs is not there, or is taken.</summary>
    Rejected = 5,

    /// <summary>Done in part. The errors say for which ports it was not.</summary>
    PerformedWithErrors = 6,

    /// <summary>Anything from 7 to 63, which are reserved, or past them.</summary>
    /// <remarks>Read, and never sent.</remarks>
    Other = 7,
}

/// <summary>
/// The actions of S3F17, as strings, because that is what they are on the wire.
/// </summary>
/// <remarks>
/// <para>
/// <c>CARRIERACTION</c> is text, so this class is a convenience and deliberately not a limit: a host may
/// send a machine an action of its own, and a <see cref="CarrierManager"/> refuses what it does not know
/// with <see cref="CarrierAcknowledgement.InvalidCommand"/>.
/// </para>
/// <para>
/// Comparison is ordinal and case-sensitive. What a <em>port</em> does is not here: reserving one and
/// putting it in service are S3F25 and in <see cref="PortActions"/>, and its access mode is S3F27.
/// </para>
/// </remarks>
public static class CarrierActions
{
    /// <summary>Tie a carrier that is coming to a port, and reserve the port for it.</summary>
    /// <remarks>Needs both. The machine then agrees the carrier's identifier by itself when it reads it there.</remarks>
    public const string Bind = "Bind";

    /// <summary>Undo a <see cref="Bind"/> before the carrier arrives.</summary>
    /// <remarks>Needs the carrier or the port; the carrier decides when both are given.</remarks>
    public const string CancelBind = "CancelBind";

    /// <summary>Tell the machine that a carrier is coming, to no port in particular.</summary>
    public const string CarrierNotification = "CarrierNotification";

    /// <summary>Take back a <see cref="CarrierNotification"/>.</summary>
    public const string CancelCarrierNotification = "CancelCarrierNotification";

    /// <summary>Settle the verification that is waiting, in the carrier's favour.</summary>
    /// <remarks>
    /// For a carrier the machine could not name, the port is needed as well: the host is telling it what
    /// the carrier there is.
    /// </remarks>
    public const string ProceedWithCarrier = "ProceedWithCarrier";

    /// <summary>Settle the verification that is waiting against the carrier. It is to be unloaded.</summary>
    /// <remarks>Names a carrier the machine could not, the way <see cref="ProceedWithCarrier"/> does.</remarks>
    public const string CancelCarrier = "CancelCarrier";

    /// <summary>Unload whatever carrier belongs to a port.</summary>
    public const string CancelCarrierAtPort = "CancelCarrierAtPort";

    /// <summary>Move a carrier from the machine's buffer to a load port.</summary>
    public const string CarrierOut = "CarrierOut";

    /// <summary>Undo a <see cref="CarrierOut"/> that has not happened yet.</summary>
    public const string CancelCarrierOut = "CancelCarrierOut";

    /// <summary>Move a carrier that waits to be unloaded back into the machine's buffer.</summary>
    public const string CarrierIn = "CarrierIn";

    /// <summary>Start over with a carrier that is ready to be unloaded, without unloading it.</summary>
    /// <remarks>The only way back from <see cref="CarrierAccessStatus.CarrierComplete"/>: what begins is a new carrier with the same name.</remarks>
    public const string CarrierReCreate = "CarrierReCreate";

    /// <summary>Let go of a carrier the port holds, so that it can be taken.</summary>
    /// <remarks>Needs the carrier or the port, and when both are given they have to belong together.</remarks>
    public const string CarrierRelease = "CarrierRelease";

    /// <summary>Whether what the host says about the carrier is part of the action.</summary>
    /// <remarks>With the others it means nothing, and a machine passes over it.</remarks>
    internal static bool TakesProperties(string action)
        => action is Bind or CarrierNotification or ProceedWithCarrier or CarrierReCreate;
}

/// <summary>The actions of S3F25, as strings.</summary>
/// <remarks>Free text like <see cref="CarrierActions"/>, ordinal and case-sensitive.</remarks>
public static class PortActions
{
    /// <summary>Put a port in service or out of it. Needs <c>ServiceStatus</c>.</summary>
    public const string ChangeServiceStatus = "ChangeServiceStatus";

    /// <summary>Hold a port for a carrier that has not arrived.</summary>
    public const string ReserveAtPort = "ReserveAtPort";

    /// <summary>Give a held port back.</summary>
    public const string CancelReservationAtPort = "CancelReservationAtPort";
}

/// <summary>What a host asks for - S3F17.</summary>
public sealed class CarrierActionRequest
{
    /// <summary>Gets what to do - <c>CARRIERACTION</c>. See <see cref="CarrierActions"/>.</summary>
    public required string Action { get; init; }

    /// <summary>Gets which carrier - <c>CARRIERID</c>. Empty for an action that names none.</summary>
    public string CarrierId { get; init; } = string.Empty;

    /// <summary>Gets which port - <c>PTN</c>. <see langword="null"/> for an action that names none.</summary>
    public byte? PortId { get; init; }

    /// <summary>Gets what is said about the carrier, or <see langword="null"/> for nothing.</summary>
    /// <remarks>
    /// Read with <c>Bind</c>, <c>CarrierNotification</c>, <c>ProceedWithCarrier</c> and
    /// <c>CarrierReCreate</c>. The others pass over it.
    /// </remarks>
    public CarrierProperties? Properties { get; init; }

    /// <summary>Gets any attribute that <see cref="Properties"/> has no place for.</summary>
    /// <remarks>
    /// For a machine that has attributes of its own. A <see cref="CarrierManager"/> has none, so it
    /// refuses a request with one of these and says which name it does not know. Sending a request
    /// takes these items: build new ones for each.
    /// </remarks>
    public IReadOnlyList<ObjectAttribute> OtherAttributes { get; init; } = [];
}

/// <summary>What a host asks of a port - S3F25.</summary>
public sealed class PortActionRequest
{
    /// <summary>Gets what to do - <c>PORTACTION</c>. See <see cref="PortActions"/>.</summary>
    public required string Action { get; init; }

    /// <summary>Gets which port - <c>PTN</c>. <see langword="null"/> sends none, which every action here refuses.</summary>
    public byte? PortId { get; init; }

    /// <summary>Gets the <c>ServiceStatus</c> of <c>ChangeServiceStatus</c>: whether the port is to be in service.</summary>
    public bool? InService { get; init; }

    /// <summary>Gets any other parameter - <c>PARAMNAME</c> and <c>PARAMVAL</c>.</summary>
    /// <remarks>
    /// For a machine with parameters of its own. A <see cref="CarrierManager"/> has none and refuses one.
    /// Sending a request takes these items: build new ones for each.
    /// </remarks>
    public IReadOnlyList<ObjectAttribute> OtherParameters { get; init; } = [];
}

/// <summary>What the machine answered - S3F18, S3F20, S3F26 or S3F32.</summary>
public sealed class CarrierActionResult
{
    /// <summary>Gets the answer - <c>CAACK</c>.</summary>
    public required CarrierAcknowledgement Acknowledgement { get; init; }

    /// <summary>Gets what was wrong. Empty when nothing was.</summary>
    /// <remarks>Every refusal this package gives has at least one, and its text names the state that refused.</remarks>
    public IReadOnlyList<ServiceError> Errors { get; init; } = [];

    /// <summary>Gets a value indicating whether it was done, or will be.</summary>
    public bool IsAccepted
        => Acknowledgement is CarrierAcknowledgement.Performed or CarrierAcknowledgement.WillBePerformed;

    /// <summary>Returns the answer and what was wrong.</summary>
    /// <returns>For example <c>CannotPerformNow: 17 port 1 is OutOfService.</c></returns>
    public override string ToString()
        => Errors.Count == 0 ? $"{Acknowledgement}" : $"{Acknowledgement}: {string.Join("; ", Errors)}";

    internal static CarrierActionResult Ok { get; } = new() { Acknowledgement = CarrierAcknowledgement.Performed };

    internal static CarrierActionResult Deferred { get; } = new() { Acknowledgement = CarrierAcknowledgement.WillBePerformed };

    internal static CarrierActionResult Refused(CarrierAcknowledgement acknowledgement, params IReadOnlyList<ServiceError> errors)
        => new() { Acknowledgement = acknowledgement, Errors = errors };

    /// <summary>A refusal by code alone: which <c>CAACK</c> a code goes with is the same everywhere.</summary>
    internal static CarrierActionResult Refused(uint code, string text)
        => Refused(AcknowledgementOf(code), new ServiceError(code, text));

    internal static CarrierAcknowledgement AcknowledgementOf(uint code) => code switch
    {
        ServiceErrorCodes.CommandNotValidForState => CarrierAcknowledgement.CannotPerformNow,
        ServiceErrorCodes.InvalidCommand or ServiceErrorCodes.UnsupportedOption => CarrierAcknowledgement.InvalidCommand,
        ServiceErrorCodes.ObjectIdentifierInUse
            or ServiceErrorCodes.LoadPortDoesNotExist
            or ServiceErrorCodes.LoadPortInUse
            or ServiceErrorCodes.MissingCarrier => CarrierAcknowledgement.Rejected,
        _ => CarrierAcknowledgement.InvalidData,
    };
}

/// <summary>A port that did not take a new access mode, and why - an entry of S3F28.</summary>
public sealed class PortError
{
    /// <summary>Says what is wrong with a port.</summary>
    /// <param name="portId">Which port - <c>PTN</c>. <see langword="null"/> when it could not be read.</param>
    /// <param name="error">What is wrong.</param>
    /// <exception cref="ArgumentNullException"><paramref name="error"/> is <see langword="null"/>.</exception>
    public PortError(byte? portId, ServiceError error)
    {
        ArgumentNullException.ThrowIfNull(error);

        PortId = portId;
        Error = error;
    }

    /// <summary>Gets which port, or <see langword="null"/> when the answer did not say so that it could be read.</summary>
    public byte? PortId { get; }

    /// <summary>Gets what is wrong.</summary>
    public ServiceError Error { get; }

    /// <summary>Returns the port and what is wrong with it.</summary>
    /// <returns>For example <c>port 1: 17 port 1 is reserved.</c></returns>
    public override string ToString() => $"port {PortId?.ToString() ?? "?"}: {Error}";
}

/// <summary>What the machine answered to a change of access mode - S3F28.</summary>
public sealed class ChangeAccessResult
{
    /// <summary>Gets the answer - <c>CAACK</c>.</summary>
    /// <remarks><see cref="CarrierAcknowledgement.PerformedWithErrors"/> when some of the ports changed.</remarks>
    public required CarrierAcknowledgement Acknowledgement { get; init; }

    /// <summary>Gets the ports that did not change. The ones that did are not listed.</summary>
    public IReadOnlyList<PortError> Errors { get; init; } = [];

    /// <summary>Gets a value indicating whether every port was changed, or will be.</summary>
    public bool IsAccepted
        => Acknowledgement is CarrierAcknowledgement.Performed or CarrierAcknowledgement.WillBePerformed;
}

/// <summary>One carrier that is to be moved from the buffer to a load port.</summary>
public sealed class CarrierOutRequest
{
    internal CarrierOutRequest(string carrierId, byte? portId)
    {
        CarrierId = carrierId;
        PortId = portId;
    }

    /// <summary>Gets which carrier.</summary>
    public string CarrierId { get; }

    /// <summary>Gets which port, or <see langword="null"/> when the host leaves it to the machine.</summary>
    public byte? PortId { get; }
}
