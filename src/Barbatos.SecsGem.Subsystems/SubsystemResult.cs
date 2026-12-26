// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Subsystems;

/// <summary>How a request to a subsystem ended - <c>SSACK</c>, which is two letters on the wire.</summary>
/// <remarks>
/// The table has these five and reserves nothing, so a host that is sent another code throws rather than
/// guess what it refused. One reader's manual uses <see cref="CommunicationError"/> for everything that is
/// wrong with a request - a target, an attribute, a segment or a command it does not have - and keeps
/// <see cref="ExecutionError"/> for a request it understood and could not carry out.
/// </remarks>
public enum SubsystemResult
{
    /// <summary><c>NO</c> - it was done.</summary>
    Normal,

    /// <summary><c>EE</c> - it was understood and could not be carried out.</summary>
    ExecutionError,

    /// <summary><c>CE</c> - the request was not one this subsystem takes.</summary>
    CommunicationError,

    /// <summary><c>HE</c> - the hardware failed.</summary>
    HardwareError,

    /// <summary><c>TE</c> - the tag could not be read or written, or there is none.</summary>
    TagError,
}
