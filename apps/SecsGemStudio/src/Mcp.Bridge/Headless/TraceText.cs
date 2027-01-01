// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Text;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Headless;

/// <summary>Writes down what happened, for somebody who has only the report of a build server.</summary>
internal static class TraceText
{
    /// <summary>How many of the last events are written. What went wrong is at the end.</summary>
    private const int Most = 500;

    public static string Of(ITraceLog trace, IFrameReader frames)
    {
        var text = new StringBuilder();
        var all = trace.Read();

        if (all.Count > Most)
        {
            text.Append("... ").Append(all.Count - Most).AppendLine(" events before this are left out.");
        }

        foreach (var happened in all.Skip(all.Count - Most))
        {
            text.Append($"{Time(happened.At)}  {(happened.Lot is { } lot ? $"{lot} " : string.Empty)}{happened.Node?.ToString() ?? "-",-24}  ").AppendLine(What(happened));

            if (happened is FrameSent { Kind: FrameKind.Data } frame)
            {
                foreach (var line in frames.ToSml(frame).Split('\n'))
                {
                    text.Append("    ").AppendLine(line.TrimEnd());
                }
            }
        }

        return text.ToString();
    }

    private static string What(TraceEvent happened) => happened switch
    {
        LotChanged lot => $"{lot.Lot}: {lot.State} at step {lot.Step + 1}{(lot.Machine is { } machine ? $", {machine}" : string.Empty)}{(lot.Reason is { } reason ? $": {reason}" : string.Empty)}",
        NodeStarted => "begins",
        NodeWaiting { Until: { } until } => $"waits until {Time(until)}",
        NodeWaiting => "waits",
        NodeFinished { Port: { } port } => $"goes on at {port}",
        NodeFinished => "is done",
        FrameSent frame => $"{frame.Link} {Arrow(frame.From)} {frame.Name}{(frame.ReplyExpected ? " W" : string.Empty)}",
        FaultHappened fault => $"{fault.Link} {fault.Fault}{(fault.Name.Length > 0 ? $" {fault.Name}" : string.Empty)}",
        LinkChanged link => $"{link.Link} {link.End}: {link.State}",
        MachineChanged machine => $"{machine.Machine}: {machine.State}",
        AlarmChanged alarm => $"{alarm.Machine}: alarm {alarm.Alarm} {(alarm.IsSet ? "set" : "cleared")}",
        IssueNoted noted => noted.Issue.ToString(),
        LogWritten log => log.Text,
        DoneByHand done => $"by hand: {done.Deed.Type} {string.Join(", ", done.Deed.Parameters.Select(field => $"{field.Name}={field.Value}"))}".TrimEnd(),
        RunEnded ended => ended.Result.ToString(),
        _ => happened.GetType().Name,
    };

    private static string Time(TimeSpan at) => at.ToString(at.Days == 0 ? @"hh\:mm\:ss\.fff" : @"d\.hh\:mm\:ss\.fff", CultureInfo.InvariantCulture);

    private static string Arrow(EndpointRole from) => from == EndpointRole.Host ? "host ->" : "machine ->";
}
