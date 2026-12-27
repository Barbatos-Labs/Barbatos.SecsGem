// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <summary>
/// The status variables GEM names whose values <see cref="GemEquipment"/> keeps itself.
/// </summary>
/// <remarks>
/// <para>
/// GEM fixes a name for each and leaves the SVID to the machine, which is what
/// <see cref="GemEquipmentModelBuilder.AddStandardVariable"/> takes. The formats are those two equipment
/// makers' manuals print alike.
/// </para>
/// <para>
/// Three that GEM names are not here. The process state and the program in use are the machine's own to
/// know. The state of the spool is known here, but those manuals number it differently, one with 1 and 2
/// and the other with sums of flags, so the number to send is for whoever writes the machine's
/// documentation: <see cref="GemEquipment.SpoolState"/> is there to be read.
/// </para>
/// </remarks>
public enum GemStandardVariable
{
    /// <summary>Clock, the machine's time as sixteen characters, <c>YYYYMMDDhhmmsscc</c>. It is <see cref="GemEquipment.Now"/>.</summary>
    Clock,

    /// <summary>ControlState, a <c>U1</c> from 1 to 5, numbered as <see cref="GemControlState"/> is.</summary>
    ControlState,

    /// <summary>PreviousControlState, the same for the state before, and 0 for a machine that has not left its first.</summary>
    PreviousControlState,

    /// <summary>AlarmsEnabled, the list of every ALID the host has not disabled.</summary>
    AlarmsEnabled,

    /// <summary>AlarmsSet, the list of every ALID in alarm now.</summary>
    AlarmsSet,

    /// <summary>EventsEnabled, the list of every CEID that is reported.</summary>
    EventsEnabled,

    /// <summary>SpoolCountActual, a <c>U4</c>: how many messages are held.</summary>
    SpoolCountActual,

    /// <summary>SpoolCountTotal, a <c>U4</c>: how many were put to the spool since it last became active, room or not.</summary>
    SpoolCountTotal,

    /// <summary>
    /// SpoolStartTime, when the spool last became active, by the machine's clock and in its format.
    /// </summary>
    /// <remarks>
    /// Kept when the spool ends, unlike <see cref="GemEquipment.SpoolStartTime"/>, so that a host can still
    /// read it with the event that says so. Empty when the spool has never been active.
    /// </remarks>
    SpoolStartTime,

    /// <summary>SpoolFullTime, when the spool last filled up, in the same form. Empty when it never has.</summary>
    SpoolFullTime,

    /// <summary>MDLN, <see cref="GemOptions.ModelName"/>.</summary>
    ModelName,

    /// <summary>SOFTREV, <see cref="GemOptions.SoftwareRevision"/>.</summary>
    SoftwareRevision,
}
