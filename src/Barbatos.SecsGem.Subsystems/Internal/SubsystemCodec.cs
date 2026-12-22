// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGem.Subsystems;

/// <summary>
/// Every stream 18 body this package sends or reads, in one place.
/// </summary>
/// <remarks>
/// <para>
/// Both ends go through this class, so a change to a body is a change to both ends or it does not
/// compile.
/// </para>
/// <para>
/// <strong>What the provenance is.</strong> Not one of stream 18's sixteen rows is a definition -
/// all sixteen are flagged as a representative subset, the same showing stream 3 and stream 16
/// have, both of which ship here. What makes the stream readable anyway is the item table:
/// seventeen of the twenty names it uses are defined, and the three that are not are the
/// subsystem's own identity, name and state.
/// </para>
/// <code>
/// SSID       --   undefined - see SubsystemId, which carries either reading
/// SSNAME     --   undefined - written A, as a name is in all eight of the catalogue's ID/NAME pairs
/// SSSTATE    --   undefined - written A; every STATE item a message uses is undefined, four for four
/// SSACK      B[1] defined, four codes written for the data write and reserving 4-63
/// HCACK      B[1] defined, seven codes, the same entry GEM's S2F42 quotes
/// CPACK      B[1] defined, three codes and no zero - the list carries what was wrong
/// RCMD       A    defined
/// CPNAME     A    defined
/// CPVAL      A    defined
/// VID        U4   defined
/// SV         A    defined - narrower than E30, where a status variable may be any item
/// CEID       U4   defined
/// TIME       A16  defined
/// ALCD       B[1] defined, a bit field: top bit set/cleared, low bits a category
/// ALID       U4   defined
/// ALTX       A120 defined
/// TARGETID   A    defined
/// MID        A    defined
/// STATUS     U1   defined, and with no table of values
/// CONDITION  A    defined
/// </code>
/// <para>
/// The bodies below are therefore a careful reading of item lists whose items are nearly all
/// defined, rather than a quotation of rows that are. Where a row mirrors one of GEM's - and six
/// of the eight pairs do - the nesting follows the GEM row it mirrors, because that one <em>is</em>
/// a definition: S18F1 is S2F41's <c>L,2 { RCMD, L,n { L,2 { CPNAME, CPVAL } } }</c> with an
/// <c>SSID</c> in front, and reading it any other way would make this package disagree with the
/// firmer half of the same reference.
/// </para>
/// <para>
/// <strong>Nesting is the one thing a flat item list cannot pin down</strong>, which is why the
/// readers are more generous than the writers. Each body is written one way and read in every
/// shape a machine might plausibly send it in.
/// </para>
/// </remarks>
internal static class SubsystemCodec
{
    /// <summary>What <c>ALTX</c> is capped at in the dictionary.</summary>
    private const int AlarmTextLength = 120;

    // ------------------------------------------------------------- the identifier

    /// <summary>Writes an <c>SSID</c> in whichever format the caller chose.</summary>
    internal static SecsItem SubsystemIdBody(SubsystemId id)
        => (id.IsNumber ? SecsItem.U4(id.Number) : SecsItem.A(id.Name)).Named("SSID");

    /// <summary>
    /// Reads an <c>SSID</c> by the format it arrived in, descending into a list of one.
    /// </summary>
    /// <remarks>
    /// <strong>By format and never by content.</strong> An <c>A</c> carrying "7" is the name "7"
    /// and not the number 7, because this library cannot know a machine means them as one and
    /// guessing would make two subsystems into one. The carrier package learned this with
    /// <c>Enum.TryParse</c>, which accepted a number where a name was promised and silently put a
    /// port into the wrong access mode.
    /// <para>
    /// <strong>And a number as itself.</strong> A number no <c>U4</c> holds is not read, where it
    /// used to be clamped onto 4294967295 - which is another subsystem's number, so a command, a
    /// read or a write addressed to one the host never named. Every row that carries an
    /// <c>SSID</c> already has a way to say it could not read the body, and that is what a
    /// subsystem this end cannot name gets.
    /// </para>
    /// </remarks>
    internal static bool TryReadSubsystemId(SecsItem? item, out SubsystemId id)
    {
        id = default;

        if (item is null)
        {
            return false;
        }

        if (item.IsList)
        {
            return item.Count == 1 && TryReadSubsystemId(item.Items[0], out id);
        }

        if (item.Format.IsText())
        {
            id = SubsystemId.Named(Text(item));
            return true;
        }

        if (!TryReadU4(item, out var number))
        {
            return false;
        }

        id = SubsystemId.Numbered(number);
        return true;
    }

    // ----------------------------------------------------------------- commanding

    /// <summary>S18F1 - <c>L,3 { SSID, RCMD, L,n { L,2 { CPNAME, CPVAL } } }</c>.</summary>
    internal static SecsItem CommandBody(SubsystemCommand command)
    {
        var parameters = new SecsItem[command.Parameters.Count];

        for (var i = 0; i < command.Parameters.Count; i++)
        {
            parameters[i] = SecsItem.L(
                SecsItem.A(command.Parameters[i].Name).Named("CPNAME"),
                SecsItem.A(command.Parameters[i].Value).Named("CPVAL"));
        }

        return SecsItem.L(
            SubsystemIdBody(command.Subsystem),
            SecsItem.A(command.Command).Named("RCMD"),
            SecsItem.L(parameters));
    }

    /// <summary>Reads S18F1.</summary>
    /// <param name="body">The message body.</param>
    /// <param name="command">The command, holding only the parameters that could be read.</param>
    /// <param name="faults">One per parameter that could not be read and can still be named.</param>
    /// <param name="parametersRead">
    /// Whether every parameter was read. When it is not, the command must not run: the caller
    /// answers <c>HCACK</c> 3 with <paramref name="faults"/> and never asks the store.
    /// </param>
    /// <returns><see langword="false"/> when there is no subsystem or command to answer about.</returns>
    /// <remarks>
    /// <strong>A list of n parameters is n.</strong> An entry short of a name and a value used to be
    /// dropped and a name or value that was not text read as the empty string, so a store ran the
    /// command with fewer parameters than the host sent, or with a value the host never sent, and
    /// S18F2 could say Accepted. Both items are <c>A</c> in the dictionary and neither is inferred,
    /// so what is not text is refused: <c>CPACK</c> 1 for a name, 3 for a value or for an entry
    /// with no value. A repeated name is kept twice, because <see cref="SubsystemCommand.Parameters"/>
    /// is a list and can carry both.
    /// </remarks>
    internal static bool TryReadCommand(
        SecsItem? body,
        out SubsystemCommand? command,
        out List<SubsystemParameterFault> faults,
        out bool parametersRead)
    {
        command = null;
        faults = [];
        parametersRead = true;

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        // An empty command is one the sender wrote and the store may refuse by name; an item that is
        // there and is not text is not a command at all.
        if (!TryReadSubsystemId(body.Items[0], out var id)
            || (body.Items[1].Count > 0 && !body.Items[1].Format.IsText()))
        {
            return false;
        }

        List<SubsystemParameter> parameters = [];

        if (body.Count > 2)
        {
            parametersRead = TryReadParameters(body.Items[2], parameters, faults);
        }

        command = new SubsystemCommand
        {
            Subsystem = id,
            Command = Text(body.Items[1]),
            Parameters = parameters,
        };

        return true;
    }

    /// <summary>Reads S18F1's parameter list, nested or as one flat run of names and values.</summary>
    /// <returns><see langword="true"/> when every entry was a text name and a text value.</returns>
    private static bool TryReadParameters(
        SecsItem list,
        List<SubsystemParameter> parameters,
        List<SubsystemParameterFault> faults)
    {
        if (!list.IsList)
        {
            return false;
        }

        if (list.Count == 0)
        {
            return true;
        }

        var read = true;

        if (!list.Items[0].IsList)
        {
            // The flat run, which the other readers here tolerate as well: it is pairs or nothing,
            // and an odd one out is a name with no value rather than a pair to drop.
            for (var i = 0; i < list.Count; i += 2)
            {
                read &= TryReadParameter(
                    list.Items[i],
                    i + 1 < list.Count ? list.Items[i + 1] : null,
                    parameters,
                    faults);
            }

            return read;
        }

        foreach (var entry in list.Items)
        {
            if (entry is { IsList: true, Count: 2 })
            {
                read &= TryReadParameter(entry.Items[0], entry.Items[1], parameters, faults);
            }
            else
            {
                read &= TryReadParameter(entry is { IsList: true, Count: > 0 } ? entry.Items[0] : entry, null, parameters, faults);
            }
        }

        return read;
    }

    private static bool TryReadParameter(
        SecsItem name,
        SecsItem? value,
        List<SubsystemParameter> parameters,
        List<SubsystemParameterFault> faults)
    {
        if (name.IsList || !name.Format.IsText())
        {
            // A number is echoed as its digits so the host can see which entry it was; a list has
            // nothing to echo, and the HCACK says the rest.
            var echo = Word(name);

            if (echo.Length > 0)
            {
                faults.Add(new SubsystemParameterFault(echo, SubsystemParameterAcknowledgement.UnknownName));
            }

            return false;
        }

        var text = Text(name);

        if (value is null || value.IsList || !value.Format.IsText())
        {
            faults.Add(new SubsystemParameterFault(text, SubsystemParameterAcknowledgement.IllegalFormat));

            return false;
        }

        parameters.Add(new SubsystemParameter(text, Text(value)));

        return true;
    }

    /// <summary>S18F2 - <c>L,3 { SSID, HCACK, L,n { L,2 { CPNAME, CPACK } } }</c>.</summary>
    internal static SecsItem CommandResultBody(SubsystemCommandResult result)
    {
        var faults = new SecsItem[result.Faults.Count];

        for (var i = 0; i < result.Faults.Count; i++)
        {
            faults[i] = SecsItem.L(
                SecsItem.A(result.Faults[i].Name).Named("CPNAME"),
                SecsItem.B((byte)result.Faults[i].Acknowledgement).Named("CPACK"));
        }

        return SecsItem.L(
            SubsystemIdBody(result.Subsystem),
            SecsItem.B((byte)result.Acknowledgement).Named("HCACK"),
            SecsItem.L(faults));
    }

    /// <summary>Reads S18F2.</summary>
    /// <remarks>
    /// Every entry of the fault list is kept, in order, nested or as a flat run - an entry with no
    /// <c>CPACK</c> comes back with a <see langword="null"/> code rather than vanishing, and a name
    /// the machine echoed as a number is read as its digits. A list of faults one short is a
    /// parameter the host goes on believing was fine.
    /// </remarks>
    internal static bool TryReadCommandResult(
        SecsItem? body,
        out SubsystemId id,
        out byte acknowledgement,
        out List<(string Name, byte? Code)> faults)
    {
        id = default;
        acknowledgement = 0;
        faults = [];

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        if (!TryReadSubsystemId(body.Items[0], out id) || ReadCode(body.Items[1]) is not { } code)
        {
            return false;
        }

        acknowledgement = code;

        if (body.Count > 2 && body.Items[2] is { IsList: true, Count: > 0 } list)
        {
            if (list.Items[0].IsList)
            {
                foreach (var entry in list.Items)
                {
                    faults.Add(entry.IsList
                        ? (entry.Count > 0 ? Word(entry.Items[0]) : string.Empty, entry.Count > 1 ? ReadCode(entry.Items[1]) : null)
                        : (Word(entry), null));
                }
            }
            else
            {
                for (var i = 0; i < list.Count; i += 2)
                {
                    faults.Add((Word(list.Items[i]), i + 1 < list.Count ? ReadCode(list.Items[i + 1]) : null));
                }
            }
        }

        return true;
    }

    // -------------------------------------------------------------------- status

    /// <summary>S18F4 - <c>L,2 { SSID, SSSTATE }</c>.</summary>
    internal static SecsItem StatusBody(SubsystemId id, string state)
        => SecsItem.L(
            SubsystemIdBody(id),
            SecsItem.A(state).Named("SSSTATE"));

    /// <summary>Reads S18F4.</summary>
    internal static bool TryReadStatus(SecsItem? body, out SubsystemId id, out string state)
    {
        id = default;
        state = string.Empty;

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        if (!TryReadSubsystemId(body.Items[0], out id))
        {
            return false;
        }

        // Empty is "no such subsystem" here, so a state in no format this end reads is not that.
        return TryReadWord(body.Items[1], out state);
    }

    // ----------------------------------------------------------------- variables

    /// <summary>S18F5 - <c>L,2 { SSID, VID }</c>.</summary>
    internal static SecsItem VariableRequestBody(SubsystemId id, uint variableId)
        => SecsItem.L(
            SubsystemIdBody(id),
            SecsItem.U4(variableId).Named("VID"));

    /// <summary>Reads S18F5.</summary>
    internal static bool TryReadVariableRequest(SecsItem? body, out SubsystemId id, out uint variableId)
    {
        id = default;
        variableId = 0;

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        return TryReadSubsystemId(body.Items[0], out id) && TryReadU4(body.Items[1], out variableId);
    }

    /// <summary>S18F6 and S18F7 - <c>L,3 { SSID, VID, SV }</c>.</summary>
    /// <remarks>
    /// One writer for the two, because the two rows carry the same three items in the same order -
    /// which is also why the read end of a variable and the write end of one cannot be told apart
    /// by their bodies, only by their function numbers.
    /// </remarks>
    internal static SecsItem VariableBody(SubsystemVariable variable)
        => SecsItem.L(
            SubsystemIdBody(variable.Subsystem),
            SecsItem.U4(variable.VariableId).Named("VID"),
            SecsItem.A(variable.Value).Named("SV"));

    /// <summary>Reads S18F6 or S18F7.</summary>
    /// <returns>
    /// Whether all three were read. When only the value was not, <paramref name="variable"/> still
    /// says which variable it was for, so a write can be refused by its name.
    /// </returns>
    /// <remarks>
    /// Empty is "no such variable" in S18F6 and clears one in S18F7, so a value in no format this
    /// end reads is neither.
    /// </remarks>
    internal static bool TryReadVariable(SecsItem? body, out SubsystemVariable? variable)
    {
        variable = null;

        if (body is null || !body.IsList || body.Count < 3)
        {
            return false;
        }

        if (!TryReadSubsystemId(body.Items[0], out var id) || !TryReadU4(body.Items[1], out var vid))
        {
            return false;
        }

        var read = TryReadWord(body.Items[2], out var value);

        variable = new SubsystemVariable
        {
            Subsystem = id,
            VariableId = vid,
            Value = value,
        };

        return read;
    }

    /// <summary>S18F8 - <c>L,2 { SSID, SSACK }</c>.</summary>
    internal static SecsItem WriteResultBody(SubsystemId id, byte acknowledgement)
        => SecsItem.L(
            SubsystemIdBody(id),
            SecsItem.B(acknowledgement).Named("SSACK"));

    /// <summary>Reads S18F8, tolerating a bare <c>SSACK</c> from a machine that left the identifier off.</summary>
    internal static bool TryReadWriteResult(SecsItem? body, out byte acknowledgement)
    {
        acknowledgement = 0;

        if (body is null)
        {
            return false;
        }

        if (!body.IsList)
        {
            if (ReadCode(body) is not { } bare)
            {
                return false;
            }

            acknowledgement = bare;
            return true;
        }

        // The identifier is echoed and this end already knows which subsystem it asked, so the
        // code is what matters: it is read from the last item rather than the second, which is the
        // same position in both shapes.
        if (body.Count == 0 || ReadCode(body.Items[^1]) is not { } code)
        {
            return false;
        }

        acknowledgement = code;
        return true;
    }

    // ---------------------------------------------------------------- the listing

    /// <summary>S18F10 - <c>L,n { L,3 { SSID, SSNAME, SSSTATE } }</c>.</summary>
    internal static SecsItem ListBody(IReadOnlyList<Subsystem>? subsystems)
    {
        if (subsystems is null || subsystems.Count == 0)
        {
            return SecsItem.L();
        }

        var entries = new SecsItem[subsystems.Count];

        for (var i = 0; i < subsystems.Count; i++)
        {
            entries[i] = SecsItem.L(
                SubsystemIdBody(subsystems[i].Id),
                SecsItem.A(subsystems[i].Name).Named("SSNAME"),
                SecsItem.A(subsystems[i].State).Named("SSSTATE"));
        }

        return SecsItem.L(entries);
    }

    /// <summary>Reads S18F10, nested or flat.</summary>
    /// <param name="body">The reply body.</param>
    /// <param name="subsystems">Every subsystem the machine listed, or none.</param>
    /// <returns><see langword="false"/> when an entry could not be read.</returns>
    /// <remarks>
    /// <strong>A listing of n is n, or no answer.</strong> An entry short of its three fields, a
    /// flat run with fields left over and an <c>SSID</c> this end cannot read all used to be
    /// skipped, so a machine with three subsystems and one garbled entry was reported as having
    /// two - and a host that stops asking about a subsystem the machine "does not have" never
    /// learns it was there. The empty listing is the one answer that says "none".
    /// </remarks>
    internal static bool TryReadList(SecsItem? body, out List<Subsystem> subsystems)
    {
        subsystems = [];

        if (body is null || (body.IsList && body.Count == 0))
        {
            return true;
        }

        if (Entries(body, 3) is not { } entries)
        {
            return false;
        }

        foreach (var entry in entries)
        {
            if (!TryReadSubsystemId(entry[0], out var id))
            {
                subsystems = [];
                return false;
            }

            subsystems.Add(new Subsystem
            {
                Id = id,
                Name = Word(entry[1]),
                State = Word(entry[2]),
            });
        }

        return true;
    }

    // ----------------------------------------------------------- events and alarms

    /// <summary>S18F11 - <c>L,3 { SSID, CEID, TIME }</c>.</summary>
    internal static SecsItem EventBody(SubsystemEvent report)
        => SecsItem.L(
            SubsystemIdBody(report.Subsystem),
            SecsItem.U4(report.EventId).Named("CEID"),
            SecsItem.A(report.Time).Named("TIME"));

    /// <summary>Reads S18F11.</summary>
    internal static bool TryReadEvent(SecsItem? body, out SubsystemEvent? report)
    {
        report = null;

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        if (!TryReadSubsystemId(body.Items[0], out var id) || !TryReadU4(body.Items[1], out var ceid))
        {
            return false;
        }

        report = new SubsystemEvent
        {
            Subsystem = id,
            EventId = ceid,
            Time = body.Count > 2 ? Word(body.Items[2]) : string.Empty,
        };

        return true;
    }

    /// <summary>S18F13 - <c>L,4 { SSID, ALCD, ALID, ALTX }</c>.</summary>
    internal static SecsItem AlarmBody(SubsystemAlarm alarm)
        => SecsItem.L(
            SubsystemIdBody(alarm.Subsystem),
            SecsItem.B(AlarmCode(alarm.IsSet, alarm.Category)).Named("ALCD"),
            SecsItem.U4(alarm.AlarmId).Named("ALID"),
            SecsItem.A(Truncate(alarm.Text, AlarmTextLength)).Named("ALTX"));

    /// <summary>Reads S18F13.</summary>
    internal static bool TryReadAlarm(SecsItem? body, out SubsystemAlarm? alarm, out byte category)
    {
        alarm = null;
        category = 0;

        if (body is null || !body.IsList || body.Count < 3)
        {
            return false;
        }

        if (!TryReadSubsystemId(body.Items[0], out var id)
            || ReadCode(body.Items[1]) is not { } code
            || !TryReadU4(body.Items[2], out var alid))
        {
            return false;
        }

        // The top bit is whether the alarm is set; the rest is the category, which the caller maps
        // because only it has the logger to report an unnamed one with.
        category = (byte)(code & 0x7F);

        alarm = new SubsystemAlarm
        {
            Subsystem = id,
            AlarmId = alid,
            IsSet = (code & 0x80) != 0,
            Text = body.Count > 3 ? Word(body.Items[3]) : string.Empty,
        };

        return true;
    }

    /// <summary>Builds an <c>ALCD</c> from its two halves.</summary>
    internal static byte AlarmCode(bool isSet, SubsystemAlarmCategory category)
        => (byte)((isSet ? 0x80 : 0x00) | ((byte)category & 0x7F));

    // ------------------------------------------------------------- the 2D code read

    /// <summary>S18F15 - a bare <c>TARGETID</c>.</summary>
    internal static SecsItem TargetBody(string targetId) => SecsItem.A(targetId).Named("TARGETID");

    /// <summary>Reads S18F15, descending into a list of one.</summary>
    internal static bool TryReadTarget(SecsItem? item, out string targetId)
    {
        targetId = string.Empty;

        if (item is null)
        {
            return false;
        }

        if (item.IsList)
        {
            return item.Count == 1 && TryReadTarget(item.Items[0], out targetId);
        }

        return TryReadWord(item, out targetId);
    }

    /// <summary>S18F16 - <c>L,5 { TARGETID, SSACK, MID, STATUS, CONDITION }</c>.</summary>
    internal static SecsItem CodeConditionBody(SubsystemCodeCondition condition)
        => SecsItem.L(
            SecsItem.A(condition.TargetId).Named("TARGETID"),
            SecsItem.B((byte)condition.Acknowledgement).Named("SSACK"),
            SecsItem.A(condition.MaterialId).Named("MID"),
            SecsItem.U1(condition.Status).Named("STATUS"),
            SecsItem.A(condition.Condition).Named("CONDITION"));

    /// <summary>Reads S18F16.</summary>
    /// <remarks>
    /// <c>STATUS</c> is a <c>U1</c> with no table, so it is a code the caller compares, and a code
    /// is read as itself or the reply is not read: one no byte holds used to be clamped onto 255,
    /// another status, and one that was text or a list read as nought, a real one. A zero-length
    /// <c>STATUS</c> is E5's "no value" and reads as nought, as an absent one does - a reader that
    /// refused the read has nothing to report a status of.
    /// </remarks>
    internal static bool TryReadCodeCondition(
        SecsItem? body,
        out string targetId,
        out byte acknowledgement,
        out string materialId,
        out byte status,
        out string condition)
    {
        targetId = string.Empty;
        acknowledgement = 0;
        materialId = string.Empty;
        status = 0;
        condition = string.Empty;

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        if (ReadCode(body.Items[1]) is not { } code)
        {
            return false;
        }

        // An empty MID is a reader that found no code, so one this end cannot read is not that. What
        // the reader says about the code is only shown to somebody, and costs itself.
        if (!TryReadWord(body.Items[0], out targetId)
            || (body.Count > 2 && !TryReadWord(body.Items[2], out materialId)))
        {
            return false;
        }

        acknowledgement = code;

        if (body.Count > 3 && !TryReadStatusCode(body.Items[3], out status))
        {
            return false;
        }

        if (body.Count > 4)
        {
            condition = Word(body.Items[4]);
        }

        return true;
    }

    // --------------------------------------------------------- acknowledgement codes

    /// <summary>Writes a one-item acknowledgement body - <c>SSACK</c>.</summary>
    internal static SecsItem CodeBody(byte code, string name) => SecsItem.B(code).Named(name);

    /// <summary>Reads an acknowledgement code, descending into a list of one if that is what arrived.</summary>
    /// <returns>The code, or <see langword="null"/> when there is none to read.</returns>
    internal static byte? ReadCode(SecsItem? item)
    {
        if (item is null)
        {
            return null;
        }

        if (item.IsList)
        {
            return item.Count == 1 ? ReadCode(item.Items[0]) : null;
        }

        if (item.Count == 0)
        {
            return null;
        }

        if (item.Format is SecsFormat.Binary or SecsFormat.U1)
        {
            return item.FirstValueOrDefault<byte>();
        }

        return TryReadUnsigned(item, out var value) && value <= byte.MaxValue ? (byte)value : null;
    }

    // ------------------------------------------------------------------- the pieces

    /// <summary>Reads the repeating entries of a multi-entry body, nested or flat.</summary>
    /// <param name="body">The body.</param>
    /// <param name="width">How many fields an entry has.</param>
    /// <returns>
    /// The entries, each exactly <paramref name="width"/> items wide, or <see langword="null"/>
    /// when one of them is not.
    /// </returns>
    /// <remarks>
    /// Three shapes are accepted: a list of entries, which is what this library writes; one bare
    /// entry, which is a machine with one subsystem not bothering to wrap it; and a flat run of
    /// fields. An entry short of <paramref name="width"/> fields, or a flat run with fields left
    /// over, is not read at all - it used to be dropped, which reported a machine as having fewer
    /// subsystems than it listed, and padding it would invent an identifier.
    /// </remarks>
    private static List<SecsItem[]>? Entries(SecsItem body, int width)
    {
        List<SecsItem[]> entries = [];

        if (!body.IsList)
        {
            return null;
        }

        if (body.Count == 0)
        {
            return entries;
        }

        if (body.Items[0].IsList)
        {
            foreach (var entry in body.Items)
            {
                if (!entry.IsList || entry.Count < width)
                {
                    return null;
                }

                entries.Add([.. entry.Items[..width]]);
            }

            return entries;
        }

        if (body.Count % width != 0)
        {
            return null;
        }

        for (var i = 0; i < body.Count; i += width)
        {
            entries.Add([.. body.Items[i..(i + width)]]);
        }

        return entries;
    }

    /// <summary>Reads a text field, taking a number as the digits it is written with.</summary>
    /// <remarks>
    /// The tolerance that lets <c>SSSTATE</c>, <c>SSNAME</c> and <c>SV</c> be read from a machine
    /// that sends them numerically. It is deliberately <em>not</em> used for <c>SSID</c>, where the
    /// format is the identity - see <see cref="TryReadSubsystemId"/>.
    /// </remarks>
    private static string Word(SecsItem item)
    {
        if (item.IsList || item.Count == 0)
        {
            return string.Empty;
        }

        return item.Format.IsText()
            ? item.GetString().TrimEnd()
            : item.Count == 1 && TryReadUnsigned(item, out var value)
                ? value.ToString(CultureInfo.InvariantCulture)
                : string.Empty;
    }

    /// <summary>Reads a text field that may be empty, refusing one that is there and is not a word.</summary>
    private static bool TryReadWord(SecsItem item, out string word)
    {
        word = Word(item);

        return word.Length > 0 || item.Count == 0 || item.Format.IsText();
    }

    private static string Text(SecsItem item)
        => item.Format.IsText() && item.Count > 0 ? item.GetString().TrimEnd() : string.Empty;

    private static string Truncate(string? value, int length)
        => value is null ? string.Empty : value.Length <= length ? value : value[..length];

    /// <summary>Reads a <c>STATUS</c>: a byte, or nought when the item is zero-length.</summary>
    private static bool TryReadStatusCode(SecsItem item, out byte status)
    {
        status = 0;

        return item is { IsList: false, Count: 0 } || TryReadByte(item, out status);
    }

    /// <summary>Reads a field that is a byte, refusing one no byte holds.</summary>
    private static bool TryReadByte(SecsItem item, out byte value)
    {
        value = 0;

        if (!TryReadUnsigned(item, out var wide) || wide > byte.MaxValue)
        {
            return false;
        }

        value = (byte)wide;
        return true;
    }

    /// <summary>Reads a field that is a <c>U4</c>, refusing one no <c>U4</c> holds.</summary>
    private static bool TryReadU4(SecsItem item, out uint value)
    {
        value = 0;

        if (!TryReadUnsigned(item, out var wide) || wide > uint.MaxValue)
        {
            return false;
        }

        value = (uint)wide;
        return true;
    }

    /// <summary>Reads an unsigned field in whatever numeric format arrived.</summary>
    /// <remarks>
    /// <strong>Tolerant of the format, and never of the value.</strong> Every number in this
    /// stream is an identifier, a variable number or a code, and each is <em>matched</em> - a
    /// subsystem, a variable, an event or an alarm is named by it. So a value too large for its
    /// field is not read, where it used to be clamped onto the field's maximum "so as not to hide
    /// which subsystem the sender's bug is about": the clamp did not hide the subsystem, it named a
    /// different one. A refusal leaves the sender's own number in the trace.
    /// </remarks>
    private static bool TryReadUnsigned(SecsItem item, out ulong value)
    {
        value = 0;

        if (item.IsList || item.Count == 0)
        {
            return false;
        }

        switch (item.Format)
        {
            case SecsFormat.Binary:
            case SecsFormat.U1:
                value = item.FirstValueOrDefault<byte>();
                return true;
            case SecsFormat.U2:
                value = item.FirstValueOrDefault<ushort>();
                return true;
            case SecsFormat.U4:
                value = item.FirstValueOrDefault<uint>();
                return true;
            case SecsFormat.U8:
                value = item.FirstValueOrDefault<ulong>();
                return true;
            case SecsFormat.I1:
                return NonNegative(item.FirstValueOrDefault<sbyte>(), out value);
            case SecsFormat.I2:
                return NonNegative(item.FirstValueOrDefault<short>(), out value);
            case SecsFormat.I4:
                return NonNegative(item.FirstValueOrDefault<int>(), out value);
            case SecsFormat.I8:
                return NonNegative(item.FirstValueOrDefault<long>(), out value);
            default:
                return false;
        }
    }

    private static bool NonNegative(long signed, out ulong value)
    {
        value = signed < 0 ? 0 : (ulong)signed;
        return signed >= 0;
    }
}
