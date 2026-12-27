// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Hsms;

/// <summary>
/// Decides which primaries cross a connection at the moment, in either direction.
/// </summary>
/// <remarks>
/// <para>
/// GEM equipment that is off-line answers nearly everything its host asks with function 0 and starts
/// nearly nothing itself, and that is a rule about the machine and not about one package of messages.
/// The packages that share a link do not know each other, so the rule is kept where they meet.
/// </para>
/// <para>
/// <strong>Only primaries are asked about</strong>, and never those of stream 9. A reply finishes
/// something that was let through, and an error report has to be heard for the fault to be found.
/// </para>
/// <para>
/// Both members are called on whichever thread is sending or receiving, and at the moment it matters,
/// so they have to be quick and must not call back into the connection.
/// </para>
/// </remarks>
public interface ISecsPrimaryGate
{
    /// <summary>Whether a primary from the far end may reach its handler.</summary>
    /// <param name="stream">Its stream.</param>
    /// <param name="function">Its function.</param>
    /// <returns>
    /// <see langword="false"/> to have the connection answer it with function 0 of its stream, or to
    /// drop it when it asks for no reply.
    /// </returns>
    /// <remarks>
    /// Asked when the message's turn comes, behind whatever arrived before it: a host that says "go
    /// off-line" and then asks something else is answered in that order.
    /// </remarks>
    bool MayArrive(byte stream, byte function);

    /// <summary>Whether this end may send a primary.</summary>
    /// <param name="primary">The message.</param>
    /// <returns><see langword="false"/> to have the send throw a <see cref="SecsException"/> instead.</returns>
    bool MayLeave(SecsMessage primary);
}
