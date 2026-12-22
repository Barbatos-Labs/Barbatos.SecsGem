// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Material;

/// <summary>The answer to an offer of material - <c>RSACK</c>.</summary>
public enum MaterialSendAcknowledgement : byte
{
    /// <summary>The receiver will take it.</summary>
    Accepted = 0,

    /// <summary>There is no such port.</summary>
    InvalidPort = 1,

    /// <summary>Something is on that port.</summary>
    PortOccupied = 2,

    /// <summary>Busy: offer it again later.</summary>
    Busy = 3,

    /// <summary>A code from 4 up, which is reserved.</summary>
    /// <remarks>One source gives 4 a meaning, that nobody but the operator may do this now. The other reserves it.</remarks>
    Other = 4,
}

/// <summary>The answer to a request for material - <c>RRACK</c>.</summary>
public enum MaterialReceiveAcknowledgement : byte
{
    /// <summary>The sender will send it.</summary>
    Accepted = 0,

    /// <summary>There is no such port.</summary>
    InvalidPort = 1,

    /// <summary>There is nothing on that port.</summary>
    PortNotOccupied = 2,

    /// <summary>Busy: ask again later.</summary>
    Busy = 3,

    /// <summary>A code from 4 up, which is reserved.</summary>
    Other = 4,
}

/// <summary>Which step of the handshake a message is. The values are the function numbers.</summary>
public enum MaterialHandoffStep
{
    /// <summary>S4F1 - the sender offers material. Answered with <see cref="MaterialSendAcknowledgement"/>.</summary>
    ReadyToSend = 1,

    /// <summary>S4F3 - the sender is sending it.</summary>
    SendMaterial = 3,

    /// <summary>S4F5 - the handshake is over.</summary>
    HandshakeComplete = 5,

    /// <summary>S4F7 - the sender takes its offer back.</summary>
    NotReadyToSend = 7,

    /// <summary>S4F9 - the material is stuck at the sending end.</summary>
    StuckInSender = 9,

    /// <summary>S4F11 - the material is stuck at the receiving end.</summary>
    StuckInReceiver = 11,

    /// <summary>S4F13 - it did not arrive in time.</summary>
    SendIncompleteTimeout = 13,

    /// <summary>S4F15 - the receiver has it.</summary>
    MaterialReceived = 15,

    /// <summary>S4F17 - the receiver asks for material. Answered with <see cref="MaterialReceiveAcknowledgement"/>.</summary>
    RequestToReceive = 17,
}

/// <summary>One step of a handshake, as it arrived.</summary>
public sealed class MaterialHandoffEventArgs : EventArgs
{
    /// <summary>Gets which step it is.</summary>
    public required MaterialHandoffStep Step { get; init; }

    /// <summary>Gets which port it is about - <c>PTN</c>.</summary>
    public required byte PortId { get; init; }

    /// <summary>Gets which material - <c>MID</c>. Empty when the sender named none.</summary>
    public string MaterialId { get; init; } = string.Empty;

    /// <summary>Returns the step, the port and the material.</summary>
    /// <returns>For example <c>ReadyToSend port 1 (LOT-7)</c>.</returns>
    public override string ToString()
        => MaterialId.Length == 0 ? $"{Step} port {PortId}" : $"{Step} port {PortId} ({MaterialId})";
}
