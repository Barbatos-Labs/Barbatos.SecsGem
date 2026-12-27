// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <summary>
/// The equipment constants GEM names that <see cref="GemEquipment"/> keeps itself.
/// </summary>
/// <remarks>
/// <para>
/// GEM fixes a name for each and leaves the ECID to the machine, which is what
/// <see cref="GemEquipmentModelBuilder.AddStandardConstant"/> takes. Each is one of the
/// <see cref="GemOptions"/> the equipment was given: a host that sets one changes that option, and the
/// option says what is in force.
/// </para>
/// <para>
/// Two equipment makers' manuals print these. They agree on the numbers, and differ on the switches: a
/// <c>BOOLEAN</c> in one and a <c>U1</c> of 0 or 1 in the other. The first is sent here, and either is
/// taken.
/// </para>
/// <para>
/// WBitS10 is not here: an operator's message always asks for the answer that says it was heard.
/// </para>
/// </remarks>
public enum GemStandardConstant
{
    /// <summary>EstablishCommunicationsTimeout, a <c>U2</c> of seconds from 1. It is <see cref="GemOptions.EstablishCommunicationsRetryInterval"/>.</summary>
    /// <remarks>
    /// A wait that has begun ends when it would have. The manuals print 0 as well, and do not agree on
    /// what it does, so it is refused. An option that is no whole number of seconds is reported as the
    /// next one up, and one that no <c>U2</c> holds as 65535.
    /// </remarks>
    EstablishCommunicationsTimeout,

    /// <summary>MaxSpoolTransmit, a <c>U4</c> where 0 is no limit. It is <see cref="GemOptions.MaxSpoolTransmit"/>.</summary>
    MaxSpoolTransmit,

    /// <summary>OverWriteSpool, whether a full spool drops its oldest message for a new one. It is <see cref="IGemSpool.Overflow"/>, and <see cref="GemOptions.SpoolOverflow"/>.</summary>
    OverWriteSpool,

    /// <summary>SpoolEnabled, whether losing the host starts a spool. It is <see cref="GemOptions.SpoolingEnabled"/>.</summary>
    /// <remarks>
    /// One of the manuals calls it <c>ConfigSpool</c>. A spool that has started goes on until it has been
    /// emptied, as the other manual says. The first counts switching it off among the ways to end one,
    /// and a host that wants that sends an S6F23 to purge it.
    /// </remarks>
    SpoolEnabled,

    /// <summary>WBitS5, whether an alarm report asks for an answer. It is <see cref="GemOptions.AlarmReportsExpectReply"/>.</summary>
    /// <remarks>Not the exceptions of the same stream, which have <see cref="GemOptions.ExceptionPostsExpectReply"/>.</remarks>
    WBitS5,

    /// <summary>WBitS6, whether an event report or a trace asks for an answer. It is <see cref="GemOptions.EventReportsExpectReply"/>.</summary>
    WBitS6,

    /// <summary>TimeFormat, a <c>U1</c>: 0 for twelve characters, 1 for sixteen, 2 for the extended form. It is <see cref="GemOptions.TimeFormat"/>.</summary>
    /// <remarks>
    /// Of the two manuals one prints a <c>U4</c>, and one describes the constant without the 2 and the
    /// times with it.
    /// </remarks>
    TimeFormat,
}
