// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGem.ProcessJobs;

/// <summary>
/// Every stream 16 body this package sends or reads, in one place.
/// </summary>
/// <remarks>
/// <para>
/// Both ends go through this class, so a change to a body is a change to both ends or it does not
/// compile. That matters here as much as it did for stream 3, and for the same reason.
/// </para>
/// <para>
/// <strong>Not one row of stream 16 is firm.</strong> The catalogue carries a flag for entries its
/// source marks as a representative subset rather than a definition, and for stream 16 it is set
/// on all twenty-eight rows - where stream 12, for comparison, has seventeen of nineteen firm.
/// Five of the thirteen item names those rows use have no dictionary entry at all. So the bodies
/// below are read off the item lists and the formats of the items that <em>are</em> defined, and
/// they are a careful reading rather than a quotation.
/// </para>
/// <para>
/// What makes this stream better off than stream 3 is that every one of the five undefined names
/// has a defined item beside it doing the same job, so none of them had to be invented from
/// nothing:
/// </para>
/// <code>
/// PJID      written A, as PRJOBID is - the dictionary's own name for a process job identifier
/// MTRLID    written A, as MID is - the dictionary's own name for a material identifier
/// PJACK     written B[1] with PREACK's two values: 0 accepted, 1 rejected
/// JOBSTATE  written U1 with PRSTATE's ten code values, which are E40's state model outright
/// QPOSN     written U2, as PRJOBSPACE is - the one item E40 defines for counting process jobs
/// </code>
/// <para>
/// The defined ones are written as the dictionary gives them: <c>PPID</c> <c>A</c>, <c>RCMD</c>
/// <c>A</c>, <c>CPNAME</c> and <c>CPVAL</c> <c>A</c>, <c>CMDA</c>, <c>CPACK</c> and <c>HCACK</c>
/// <c>B[1]</c>, <c>TIME</c> <c>A[16]</c> - and the timestamp is written in the same sixteen
/// characters the GEM package writes, so a host sees one format across this stack.
/// </para>
/// <para>
/// Everything is read out of any format that could carry it: a state or a code in any numeric
/// format, a state as its name in text, a list of one where a bare item was expected. It is only
/// what this library <em>writes</em> that the inferences decide, and if a machine disagrees, this
/// file is the only one to change.
/// </para>
/// </remarks>
internal static class ProcessJobCodec
{
    /// <summary>The sixteen characters <c>TIME</c> is, matching what the GEM package writes.</summary>
    private const string TimeFormat = "yyyyMMddHHmmssff";

    // ------------------------------------------------------------ one identifier

    /// <summary>S16F5, S16F9 and S16F19 - a bare <c>PRJOBID</c>.</summary>
    internal static SecsItem JobIdBody(string processJobId) => SecsItem.A(processJobId).Named("PRJOBID");

    /// <summary>Reads a bare identifier, or the first entry of a list somebody wrapped it in.</summary>
    internal static string? TryReadJobId(SecsItem? item)
    {
        if (item is null)
        {
            return null;
        }

        if (item.IsList)
        {
            return item.Count == 1 ? TryReadJobId(item.Items[0]) : null;
        }

        var text = Text(item);

        return text.Length == 0 ? null : text;
    }

    // ------------------------------------------------------------------- create

    /// <summary>S16F1 - Process Job Create Request.</summary>
    /// <remarks>
    /// Three items, because that is what the catalogue lists: the identifier, the recipe and the
    /// material. Everything else a job has - how its recipe may be tuned, whether it starts
    /// itself, what order its material goes in - is an attribute, and a host sets those over
    /// stream 14 before the machine takes the job up. This package does not add fields to a body
    /// to save a host a second transaction.
    /// </remarks>
    internal static SecsItem CreateBody(string processJobId, string recipeId, IReadOnlyList<string> material)
        => SecsItem.L(
            SecsItem.A(processJobId).Named("PRJOBID"),
            SecsItem.A(recipeId).Named("PPID"),
            MaterialList(material));

    /// <summary>Reads S16F1.</summary>
    internal static bool TryReadCreate(
        SecsItem? body,
        out string processJobId,
        out string recipeId,
        out List<string> material)
    {
        processJobId = string.Empty;
        recipeId = string.Empty;
        material = [];

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        processJobId = Text(body.Items[0]);
        recipeId = Text(body.Items[1]);

        if (body.Count > 2)
        {
            if (ReadMaterial(body.Items[2]) is not { } read || read.Contains(string.Empty))
            {
                return false;
            }

            material = read;
        }

        return processJobId.Length > 0;
    }

    /// <summary>S16F2, S16F10, S16F16 and S16F26 - an identifier and a <c>PJACK</c>.</summary>
    internal static SecsItem AcknowledgeBody(string processJobId, ProcessJobAcknowledgement acknowledgement)
        => SecsItem.L(
            SecsItem.A(processJobId).Named("PRJOBID"),
            SecsItem.B((byte)acknowledgement).Named("PJACK"));

    /// <summary>Reads one of those replies.</summary>
    internal static ProcessJobAcknowledgement? TryReadAcknowledge(SecsItem? body)
    {
        if (body is null)
        {
            return null;
        }

        // A bare code, which is what S16F12 and S16F30 carry, and the second element of a pair,
        // which is what the rest do.
        if (!body.IsList)
        {
            return Code(body) is { } bare ? Acknowledgement(bare) : null;
        }

        if (body.Count == 1)
        {
            return TryReadAcknowledge(body.Items[0]);
        }

        return body.Count >= 2 && Code(body.Items[1]) is { } code ? Acknowledgement(code) : null;
    }

    /// <summary>S16F12 and S16F30 - a bare <c>PJACK</c>.</summary>
    internal static SecsItem AcknowledgeOnlyBody(ProcessJobAcknowledgement acknowledgement)
        => SecsItem.B((byte)acknowledgement).Named("PJACK");

    // ------------------------------------------------------------------ command

    /// <summary>S16F3 - Process Job Command Send.</summary>
    internal static SecsItem CommandBody(string processJobId, string command)
        => SecsItem.L(
            SecsItem.A(processJobId).Named("PRJOBID"),
            SecsItem.A(command).Named("RCMD"));

    /// <summary>Reads S16F3.</summary>
    internal static bool TryReadCommand(SecsItem? body, out string processJobId, out string command)
    {
        processJobId = string.Empty;
        command = string.Empty;

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        processJobId = Text(body.Items[0]);
        command = Text(body.Items[1]);

        return processJobId.Length > 0 && command.Length > 0;
    }

    /// <summary>S16F4 - an identifier and a <c>CMDA</c>.</summary>
    internal static SecsItem CommandResultBody(string processJobId, ProcessJobCommandAcknowledgement acknowledgement)
        => SecsItem.L(
            SecsItem.A(processJobId).Named("PRJOBID"),
            SecsItem.B((byte)acknowledgement).Named("CMDA"));

    /// <summary>Reads S16F4.</summary>
    internal static ProcessJobCommandAcknowledgement? TryReadCommandResult(SecsItem? body)
    {
        if (body is null)
        {
            return null;
        }

        if (!body.IsList)
        {
            return Code(body) is { } bare ? CommandAcknowledgement(bare) : null;
        }

        if (body.Count == 1)
        {
            return TryReadCommandResult(body.Items[0]);
        }

        return body.Count >= 2 && Code(body.Items[1]) is { } code ? CommandAcknowledgement(code) : null;
    }

    /// <summary>S16F23 - Process Job Multi-Command Send.</summary>
    internal static SecsItem MultiCommandBody(IReadOnlyList<string> processJobIds, string command)
    {
        var jobs = new SecsItem[processJobIds.Count];

        for (var i = 0; i < processJobIds.Count; i++)
        {
            jobs[i] = SecsItem.A(processJobIds[i]).Named("PRJOBID");
        }

        return SecsItem.L(SecsItem.L(jobs), SecsItem.A(command).Named("RCMD"));
    }

    /// <summary>Reads S16F23.</summary>
    internal static bool TryReadMultiCommand(SecsItem? body, out List<string> processJobIds, out string command)
    {
        processJobIds = [];
        command = string.Empty;

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        command = Text(body.Items[^1]);

        // One CMDA per job named, so a name this end cannot read refuses the message rather than
        // leaving a job out of the answer - the command would otherwise be performed on fewer jobs
        // than the host named, and the reply would be one entry short with nothing to say why. A
        // blank name is kept: it is a job nobody has, and S16F24 says so in its place.
        if (ReadMaterial(body.Items[0]) is not { } read)
        {
            return false;
        }

        processJobIds = read;

        return processJobIds.Count > 0 && command.Length > 0;
    }

    /// <summary>S16F24 - one <c>CMDA</c> per job.</summary>
    internal static SecsItem MultiCommandResultBody(IReadOnlyList<ProcessJobCommandResult> results)
    {
        var entries = new SecsItem[results.Count];

        for (var i = 0; i < results.Count; i++)
        {
            entries[i] = SecsItem.L(
                SecsItem.A(results[i].ProcessJobId).Named("PRJOBID"),
                SecsItem.B((byte)results[i].Acknowledgement).Named("CMDA"));
        }

        return SecsItem.L(entries);
    }

    /// <summary>Reads S16F24.</summary>
    internal static bool TryReadMultiCommandResult(SecsItem? body, out List<ProcessJobCommandResult> results)
    {
        results = [];

        if (body is null || !body.IsList)
        {
            return false;
        }

        if (Entries(body, 2) is not { } entries)
        {
            return false;
        }

        foreach (var fields in entries)
        {
            // An answer this end cannot read keeps its place as Other: the job it is about was
            // named, and "cannot perform now" is something the machine did not say.
            results.Add(new ProcessJobCommandResult
            {
                ProcessJobId = Text(fields[0]),
                Acknowledgement = Code(fields[1]) is { } code
                    ? CommandAcknowledgement(code)
                    : ProcessJobCommandAcknowledgement.Other,
            });
        }

        return true;
    }

    // ------------------------------------------------------------------- status

    /// <summary>S16F6 - Process Job Status Data.</summary>
    internal static SecsItem StatusBody(ProcessJob job) => SecsItem.L(
        SecsItem.A(job.ProcessJobId).Named("PRJOBID"),
        SecsItem.A(job.RecipeId).Named("PPID"),
        SecsItem.U1((byte)job.State).Named("JOBSTATE"));

    /// <summary>Reads S16F6.</summary>
    internal static ProcessJobStatus? TryReadStatus(SecsItem? body)
    {
        if (body is null || !body.IsList || body.Count < 3)
        {
            return null;
        }

        var processJobId = Text(body.Items[0]);

        if (processJobId.Length == 0)
        {
            return null;
        }

        var (state, code) = ReadState(body.Items[2]);

        return new ProcessJobStatus
        {
            ProcessJobId = processJobId,
            RecipeId = Text(body.Items[1]),
            State = state,
            StateCode = code,
        };
    }

    /// <summary>S16F8 - Process Job List Data.</summary>
    internal static SecsItem ListBody(IReadOnlyList<ProcessJob> jobs)
    {
        var entries = new SecsItem[jobs.Count];

        for (var i = 0; i < jobs.Count; i++)
        {
            entries[i] = StatusBody(jobs[i]);
        }

        return SecsItem.L(entries);
    }

    /// <summary>Reads S16F8.</summary>
    internal static bool TryReadList(SecsItem? body, out List<ProcessJobStatus> jobs)
    {
        jobs = [];

        if (body is null || !body.IsList)
        {
            return false;
        }

        if (Entries(body, 3) is not { } entries)
        {
            return false;
        }

        foreach (var fields in entries)
        {
            var processJobId = Text(fields[0]);

            if (processJobId.Length == 0)
            {
                return false;
            }

            var (state, code) = ReadState(fields[2]);

            jobs.Add(new ProcessJobStatus
            {
                ProcessJobId = processJobId,
                RecipeId = Text(fields[1]),
                State = state,
                StateCode = code,
            });
        }

        return true;
    }

    // ------------------------------------------------------------- event report

    /// <summary>S16F11 - Process Job Event Report Send.</summary>
    internal static SecsItem EventReportBody(string processJobId, ProcessJobState state, DateTimeOffset at)
        => SecsItem.L(
            SecsItem.A(processJobId).Named("PRJOBID"),
            SecsItem.U1((byte)state).Named("JOBSTATE"),
            SecsItem.A(at.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture)).Named("TIME"));

    /// <summary>Reads S16F11.</summary>
    internal static ProcessJobStateReport? TryReadEventReport(SecsItem? body)
    {
        if (body is null || !body.IsList || body.Count < 2)
        {
            return null;
        }

        var processJobId = Text(body.Items[0]);

        if (processJobId.Length == 0)
        {
            return null;
        }

        var (state, code) = ReadState(body.Items[1]);

        return new ProcessJobStateReport
        {
            ProcessJobId = processJobId,
            State = state,
            StateCode = code,
            At = body.Count > 2 ? ReadTime(body.Items[2]) : null,
        };
    }

    /// <summary>S16F29 - Process Job Queue Status Report Send.</summary>
    internal static SecsItem QueueReportBody(IReadOnlyList<ProcessJob> jobs)
    {
        var entries = new SecsItem[jobs.Count];

        for (var i = 0; i < jobs.Count; i++)
        {
            entries[i] = SecsItem.L(
                SecsItem.A(jobs[i].ProcessJobId).Named("PRJOBID"),
                SecsItem.U1((byte)jobs[i].State).Named("JOBSTATE"));
        }

        return SecsItem.L(entries);
    }

    /// <summary>Reads S16F29.</summary>
    internal static bool TryReadQueueReport(SecsItem? body, out List<ProcessJobQueueEntry> jobs)
    {
        jobs = [];

        if (body is null || !body.IsList)
        {
            return false;
        }

        if (Entries(body, 2) is not { } entries)
        {
            return false;
        }

        foreach (var fields in entries)
        {
            var processJobId = Text(fields[0]);

            if (processJobId.Length == 0)
            {
                return false;
            }

            var (state, code) = ReadState(fields[1]);

            jobs.Add(new ProcessJobQueueEntry
            {
                ProcessJobId = processJobId,
                State = state,
                StateCode = code,
            });
        }

        return true;
    }

    // ------------------------------------------------------------------ material

    /// <summary>S16F15 and S16F25 - an identifier and a list of material.</summary>
    internal static SecsItem MaterialBody(string processJobId, IReadOnlyList<string> material)
        => SecsItem.L(SecsItem.A(processJobId).Named("PRJOBID"), MaterialList(material));

    /// <summary>Reads S16F15 and S16F25.</summary>
    internal static bool TryReadMaterial(SecsItem? body, out string processJobId, out List<string> material)
    {
        processJobId = string.Empty;
        material = [];

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        processJobId = Text(body.Items[0]);

        // A material identifier that cannot be read, or reads as nothing, refuses the message
        // rather than leaving the list one shorter: S16F25 binds the list it is given in place of
        // the one the job had, so a list of one unreadable MID used to unbind every material.
        if (ReadMaterial(body.Items[1]) is not { } read || read.Contains(string.Empty))
        {
            return false;
        }

        material = read;

        return processJobId.Length > 0;
    }

    // ---------------------------------------------------------------- the queue

    /// <summary>S16F20 - Process Job Queue Position Data.</summary>
    internal static SecsItem QueuePositionBody(string processJobId, ushort position, ProcessJobState state)
        => SecsItem.L(
            SecsItem.A(processJobId).Named("PRJOBID"),
            SecsItem.U2(position).Named("QPOSN"),
            SecsItem.U1((byte)state).Named("JOBSTATE"));

    /// <summary>Reads S16F20.</summary>
    internal static ProcessJobQueuePosition? TryReadQueuePosition(SecsItem? body)
    {
        if (body is null || !body.IsList || body.Count < 3)
        {
            return null;
        }

        var processJobId = Text(body.Items[0]);

        // The position is the whole of what this reply is for, and nought is one of its answers - a
        // job that is not waiting - so a place that cannot be read is not reported as that one.
        if (processJobId.Length == 0
            || !TryReadUnsigned(body.Items[1], out var position)
            || position > ushort.MaxValue)
        {
            return null;
        }

        var (state, code) = ReadState(body.Items[2]);

        return new ProcessJobQueuePosition
        {
            ProcessJobId = processJobId,
            Position = (ushort)position,
            State = state,
            StateCode = code,
        };
    }

    /// <summary>S16F21 - Process Job Queue Reorder Send.</summary>
    internal static SecsItem ReorderBody(IReadOnlyList<string> processJobIds) => MaterialList(processJobIds);

    /// <summary>Reads S16F21.</summary>
    /// <returns>
    /// The jobs in their new order, or <see langword="null"/> when one of them cannot be read - a
    /// reorder one entry short of what the host sent could match the queue and be performed.
    /// </returns>
    internal static List<string>? ReadReorder(SecsItem? body) => body is null ? [] : ReadMaterial(body);

    /// <summary>S16F22 - a bare <c>HCACK</c>.</summary>
    internal static SecsItem HostCommandAcknowledgeBody(byte acknowledgement)
        => SecsItem.B(acknowledgement).Named("HCACK");

    /// <summary>Reads S16F22.</summary>
    internal static byte? TryReadHostCommandAcknowledge(SecsItem? body)
        => body is null ? null : body.IsList ? body.Count == 1 ? Code(body.Items[0]) : null : Code(body);

    // -------------------------------------------------------------- parameters

    /// <summary>S16F17 - Process Job Parameter Change Send.</summary>
    internal static SecsItem ParameterChangeBody(string processJobId, IReadOnlyList<ProcessJobParameter> parameters)
    {
        var entries = new SecsItem[parameters.Count];

        for (var i = 0; i < parameters.Count; i++)
        {
            entries[i] = SecsItem.L(
                SecsItem.A(parameters[i].Name).Named("CPNAME"),
                SecsItem.A(parameters[i].Value).Named("CPVAL"));
        }

        return SecsItem.L(SecsItem.A(processJobId).Named("PRJOBID"), SecsItem.L(entries));
    }

    /// <summary>Reads S16F28.</summary>
    /// <remarks>
    /// Every parameter the machine reported or none of them. An entry that was not a name and a
    /// value used to be left out, so a host read a job as having no such parameter.
    /// </remarks>
    internal static bool TryReadParameterReport(
        SecsItem? body,
        out string processJobId,
        out List<ProcessJobParameter> parameters)
    {
        processJobId = string.Empty;
        parameters = [];

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        processJobId = Text(body.Items[0]);

        if (Entries(body.Items[1], 2) is not { } entries)
        {
            return false;
        }

        foreach (var fields in entries)
        {
            var name = Text(fields[0]);

            if (name.Length == 0 || fields[1].IsList)
            {
                return false;
            }

            parameters.Add(new ProcessJobParameter { Name = name, Value = Value(fields[1]) });
        }

        return processJobId.Length > 0;
    }

    /// <summary>Reads S16F17 on the end that changes the parameters, keeping every entry it was sent.</summary>
    /// <param name="body">The message body.</param>
    /// <param name="processJobId">Which job.</param>
    /// <param name="entries">
    /// One per entry the host sent, in its order: a parameter to change, or the <c>CPACK</c> its
    /// entry already earns - 1 for a name that is not text, echoed as its digits where it has any;
    /// 3 for an entry with no value, or a value that is a list.
    /// </param>
    /// <returns><see langword="false"/> when there is no job or no list of entries to read.</returns>
    /// <remarks>
    /// <strong>A list of n parameters is n, and S16F18 answers n codes.</strong>
    /// This end used to drop an entry it could not read, so it was neither changed nor answered - a
    /// host that sent three saw two codes and nothing about the third. A blank name is passed on,
    /// and the job answers it as a name it does not have.
    /// </remarks>
    internal static bool TryReadParameterChangeRequest(
        SecsItem? body,
        out string processJobId,
        out List<(ProcessJobParameter Parameter, ProcessJobParameterAcknowledgement? Fault)> entries)
    {
        processJobId = string.Empty;
        entries = [];

        if (body is null || !body.IsList || body.Count < 2 || !body.Items[1].IsList)
        {
            return false;
        }

        processJobId = Text(body.Items[0]);
        var list = body.Items[1];

        if (list.Count > 0 && !list.Items[0].IsList)
        {
            // The flat run: pairs or nothing, and an odd one out is a name with no value.
            for (var i = 0; i < list.Count; i += 2)
            {
                entries.Add(ParameterEntry(list.Items[i], i + 1 < list.Count ? list.Items[i + 1] : null));
            }
        }
        else
        {
            foreach (var entry in list.Items)
            {
                entries.Add(entry is { IsList: true, Count: 2 }
                    ? ParameterEntry(entry.Items[0], entry.Items[1])
                    : ParameterEntry(entry is { IsList: true, Count: > 0 } ? entry.Items[0] : entry, null));
            }
        }

        return processJobId.Length > 0;
    }

    private static (ProcessJobParameter Parameter, ProcessJobParameterAcknowledgement? Fault) ParameterEntry(
        SecsItem name,
        SecsItem? value)
    {
        if (name.IsList || !name.Format.IsText())
        {
            return (new ProcessJobParameter { Name = Value(name), Value = string.Empty },
                ProcessJobParameterAcknowledgement.NameDoesNotExist);
        }

        if (value is null || value.IsList)
        {
            return (new ProcessJobParameter { Name = Text(name), Value = string.Empty },
                ProcessJobParameterAcknowledgement.IllegalFormat);
        }

        return (new ProcessJobParameter { Name = Text(name), Value = Value(value) }, null);
    }

    /// <summary>S16F18 - one <c>CPACK</c> per parameter.</summary>
    internal static SecsItem ParameterResultBody(
        string processJobId,
        IReadOnlyList<ProcessJobParameterResult> results)
    {
        var entries = new SecsItem[results.Count];

        for (var i = 0; i < results.Count; i++)
        {
            entries[i] = SecsItem.L(
                SecsItem.A(results[i].Name).Named("CPNAME"),
                SecsItem.B((byte)results[i].Acknowledgement).Named("CPACK"));
        }

        return SecsItem.L(SecsItem.A(processJobId).Named("PRJOBID"), SecsItem.L(entries));
    }

    /// <summary>Reads S16F18.</summary>
    internal static bool TryReadParameterResult(SecsItem? body, out List<ProcessJobParameterResult> results)
    {
        results = [];

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        if (Entries(body.Items[1], 2) is not { } entries)
        {
            return false;
        }

        foreach (var fields in entries)
        {
            // A name this end cannot read is kept, blank: the codes are in the order the parameters
            // were sent, so an entry left out moved every code after it onto the wrong parameter.
            results.Add(new ProcessJobParameterResult
            {
                Name = Text(fields[0]),
                Acknowledgement = Code(fields[1]) is { } code
                    ? ParameterAcknowledgement(code)
                    : ProcessJobParameterAcknowledgement.Other,
            });
        }

        return true;
    }

    /// <summary>S16F27 - Process Job Parameter Report Request.</summary>
    internal static SecsItem ParameterRequestBody(string processJobId, IReadOnlyList<string> names)
        => SecsItem.L(SecsItem.A(processJobId).Named("PRJOBID"), NameList(names));

    /// <summary>Reads S16F27.</summary>
    internal static bool TryReadParameterRequest(SecsItem? body, out string processJobId, out List<string> names)
    {
        processJobId = string.Empty;
        names = [];

        if (body is null || !body.IsList || body.Count < 1)
        {
            return false;
        }

        processJobId = Text(body.Items[0]);

        if (body.Count > 1)
        {
            // An empty name list asks for every parameter, so a list holding a name this end cannot
            // read answers none rather than being read as that list. A blank name stays: it is a
            // name no parameter has.
            if (ReadMaterial(body.Items[1]) is not { } read)
            {
                return false;
            }

            names = read;
        }

        return processJobId.Length > 0;
    }

    /// <summary>S16F28 - Process Job Parameter Report Data.</summary>
    internal static SecsItem ParameterReportBody(string processJobId, IReadOnlyList<ProcessJobParameter> parameters)
        => ParameterChangeBody(processJobId, parameters);

    // --------------------------------------------------------------- the pieces

    private static SecsItem MaterialList(IReadOnlyList<string> material)
    {
        var entries = new SecsItem[material.Count];

        for (var i = 0; i < material.Count; i++)
        {
            entries[i] = SecsItem.A(material[i]).Named("MID");
        }

        return SecsItem.L(entries);
    }

    private static SecsItem NameList(IReadOnlyList<string> names)
    {
        var entries = new SecsItem[names.Count];

        for (var i = 0; i < names.Count; i++)
        {
            entries[i] = SecsItem.A(names[i]).Named("CPNAME");
        }

        return SecsItem.L(entries);
    }

    /// <summary>Reads a list of identifiers, or one bare identifier.</summary>
    /// <returns>
    /// One entry per element the host sent, blank ones included, or <see langword="null"/> when an
    /// element is not text - nor a list whose first item is.
    /// </returns>
    /// <remarks>
    /// <para>
    /// A zero-length list is a job with no material, which is a real thing: E40 lets a host bind
    /// material later, and S16F15 exists for exactly that.
    /// </para>
    /// <para>
    /// <strong>Which is why a list of one unreadable identifier must not become one.</strong> This
    /// used to skip an element it could not read and a blank one too, so S16F25 bound the empty
    /// list - unbinding every material the job had - S16F1 created a job without the material the
    /// host named, and S16F27, where the empty list asks for every parameter, answered with all
    /// of them. The callers decide what a blank identifier is: no material, or a name nothing has.
    /// </para>
    /// </remarks>
    private static List<string>? ReadMaterial(SecsItem item)
    {
        if (!item.IsList)
        {
            return item.Format.IsText() ? [Text(item)] : null;
        }

        List<string> material = new(item.Count);

        foreach (var entry in item.Items)
        {
            var element = entry.IsList && entry.Count > 0 ? entry.Items[0] : entry;

            if (element.IsList || !element.Format.IsText())
            {
                return null;
            }

            material.Add(Text(element));
        }

        return material;
    }

    /// <summary>Reads a <c>JOBSTATE</c>, and says what arrived when it cannot name it.</summary>
    /// <remarks>
    /// <para>
    /// Any numeric format, and text too: a machine that sends <c>Processing</c> where this library
    /// writes 3 is understood, because the names are <c>PRSTATE</c>'s own and a machine using them
    /// is not guessing. A code outside the ten the catalogue defines gives a null state and the
    /// byte it arrived as - reading an unnamed code as zero would say the job is queued.
    /// </para>
    /// <para>
    /// <strong>Which is what an unreadable one used to be read as.</strong> A list, a negative
    /// number or a zero-length item came out as code nought, and nought has a name. Nothing arrived
    /// that a byte could hold, so there is no state and no code: a null state with a code of nought
    /// is the one pair that no readable <c>JOBSTATE</c> gives, and it is what a word this library
    /// does not know already came back as. A code past 255 reads the same way, where it used to be
    /// reported as the 255 nobody sent.
    /// </para>
    /// </remarks>
    private static (ProcessJobState? State, byte Code) ReadState(SecsItem item)
    {
        // The number first, digits in a text item included, because Enum.TryParse takes a number
        // for a name: it read "5" as a state PRSTATE reserves and "77" as one nobody has.
        if (Code(item) is { } code)
        {
            return (Named(code), code);
        }

        if (item.Format.IsText())
        {
            var text = Text(item);

            foreach (var state in Enum.GetValues<ProcessJobState>())
            {
                if (string.Equals(state.ToString(), text, StringComparison.OrdinalIgnoreCase))
                {
                    return (state, (byte)state);
                }
            }
        }

        return (null, 0);
    }

    private static ProcessJobState? Named(byte code) => code switch
    {
        0 => ProcessJobState.Queued,
        1 => ProcessJobState.SettingUp,
        2 => ProcessJobState.WaitingForStart,
        3 => ProcessJobState.Processing,
        4 => ProcessJobState.ProcessComplete,
        6 => ProcessJobState.Pausing,
        7 => ProcessJobState.Paused,
        8 => ProcessJobState.Stopping,
        9 => ProcessJobState.Aborting,

        // 5 is reserved in PRSTATE and everything above 9 is nobody's, so neither gets a name.
        _ => null,
    };

    private static DateTime? ReadTime(SecsItem item)
    {
        if (!item.Format.IsText() || item.Count == 0)
        {
            return null;
        }

        var text = Text(item);

        string[] patterns = [TimeFormat, "yyyyMMddHHmmss", "yyMMddHHmmss"];

        return DateTime.TryParseExact(
            text,
            patterns,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var value)
            ? value
            : null;
    }

    private static ProcessJobAcknowledgement Acknowledgement(byte code)
        => code == 0 ? ProcessJobAcknowledgement.Accepted : ProcessJobAcknowledgement.Rejected;

    /// <summary>Reads a <c>CMDA</c>, with a reserved code reading as <c>Other</c> rather than as a refusal.</summary>
    /// <remarks>
    /// The rule the whole stack follows for acknowledgements still holds - a code E5 does not
    /// define never reads as success - but the range from 3 has a member of its own now, because
    /// folding it onto 2 reported a refusal the machine had not made. 2 means the machine said
    /// "not now"; <c>Other</c> means it said something this library cannot read.
    /// </remarks>
    private static ProcessJobCommandAcknowledgement CommandAcknowledgement(byte code) => code switch
    {
        0 => ProcessJobCommandAcknowledgement.Performed,
        1 => ProcessJobCommandAcknowledgement.DoesNotExist,
        2 => ProcessJobCommandAcknowledgement.CannotPerformNow,
        _ => ProcessJobCommandAcknowledgement.Other,
    };

    private static ProcessJobParameterAcknowledgement ParameterAcknowledgement(byte code) => code switch
    {
        0 => ProcessJobParameterAcknowledgement.Accepted,
        1 => ProcessJobParameterAcknowledgement.NameDoesNotExist,
        2 => ProcessJobParameterAcknowledgement.IllegalValue,
        3 => ProcessJobParameterAcknowledgement.IllegalFormat,
        4 => ProcessJobParameterAcknowledgement.CannotChangeNow,
        _ => ProcessJobParameterAcknowledgement.Other,
    };

    /// <summary>Splits a plural body into fixed-width entries, nested or laid out flat.</summary>
    /// <returns>
    /// One array per entry that arrived, or <see langword="null"/> when one of them is not that
    /// many items wide.
    /// </returns>
    /// <remarks>
    /// <strong>A reply's list of n is n.</strong> An entry too short, or a flat run with items left
    /// over, used to be dropped: a job missing from S16F8 is a job a host believes the machine does
    /// not have, and one missing from S16F24 is a command it never learns the fate of. A list that
    /// is not one at all read as the list of none, for the same reason and with the same result.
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

    private static string Text(SecsItem item)
        => item.Format.IsText() && item.Count > 0 ? item.GetString().TrimEnd() : string.Empty;

    /// <summary>Reads a value that should be text out of whatever format it arrived in.</summary>
    private static string Value(SecsItem item)
    {
        if (item.Format.IsText())
        {
            return Text(item);
        }

        if (item.IsList || item.Count == 0)
        {
            return string.Empty;
        }

        return item.Format switch
        {
            SecsFormat.Binary or SecsFormat.U1 => item.FirstValueOrDefault<byte>().ToString(CultureInfo.InvariantCulture),
            SecsFormat.U2 => item.FirstValueOrDefault<ushort>().ToString(CultureInfo.InvariantCulture),
            SecsFormat.U4 => item.FirstValueOrDefault<uint>().ToString(CultureInfo.InvariantCulture),
            SecsFormat.U8 => item.FirstValueOrDefault<ulong>().ToString(CultureInfo.InvariantCulture),
            SecsFormat.I1 => item.FirstValueOrDefault<sbyte>().ToString(CultureInfo.InvariantCulture),
            SecsFormat.I2 => item.FirstValueOrDefault<short>().ToString(CultureInfo.InvariantCulture),
            SecsFormat.I4 => item.FirstValueOrDefault<int>().ToString(CultureInfo.InvariantCulture),
            SecsFormat.I8 => item.FirstValueOrDefault<long>().ToString(CultureInfo.InvariantCulture),
            SecsFormat.F4 => item.FirstValueOrDefault<float>().ToString(CultureInfo.InvariantCulture),
            SecsFormat.F8 => item.FirstValueOrDefault<double>().ToString(CultureInfo.InvariantCulture),
            SecsFormat.Boolean => item.FirstValueOrDefault<bool>().ToString(),
            _ => string.Empty,
        };
    }

    /// <summary>Reads a code, or <see langword="null"/> when what arrived is not one a byte holds.</summary>
    /// <remarks>
    /// <strong>Nought is success in every acknowledgement this stream carries</strong>, and it is
    /// what text, a negative number and a code past 255 used to be read as or clamped beside: a
    /// machine that answered S16F2 with a word was reported to the host as having created the job.
    /// </remarks>
    private static byte? Code(SecsItem item)
        => TryReadUnsigned(item, out var value) && value <= byte.MaxValue ? (byte)value : null;

    /// <summary>Reads an unsigned number in whatever format arrived, digits in a text item included.</summary>
    internal static bool TryReadUnsigned(SecsItem item, out ulong value)
    {
        value = 0;

        if (item.IsList || item.Count == 0)
        {
            return false;
        }

        long signed;

        switch (item.Format)
        {
            case SecsFormat.Binary or SecsFormat.U1:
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
                signed = item.FirstValueOrDefault<sbyte>();
                break;
            case SecsFormat.I2:
                signed = item.FirstValueOrDefault<short>();
                break;
            case SecsFormat.I4:
                signed = item.FirstValueOrDefault<int>();
                break;
            case SecsFormat.I8:
                signed = item.FirstValueOrDefault<long>();
                break;
            case SecsFormat.ASCII or SecsFormat.JIS8:
                return ulong.TryParse(Text(item), CultureInfo.InvariantCulture, out value);
            default:
                return false;
        }

        value = signed < 0 ? 0 : (ulong)signed;
        return signed >= 0;
    }
}
