// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers;
using System.Runtime.InteropServices;
using Barbatos.SecsGem;
using Barbatos.SecsGem.Carriers;
using Barbatos.SecsGem.Catalog;
using Barbatos.SecsGem.ControlJobs;
using Barbatos.SecsGem.MaterialFlow;
using Barbatos.SecsGem.PerformanceFlow;
using Barbatos.SecsGem.PerformanceTracking;
using Barbatos.SecsGem.ProcessJobs;
using Barbatos.SecsGem.Productivity;
using Barbatos.SecsGem.Gem;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Mapping;
using Barbatos.SecsGem.Serialization;
using Barbatos.SecsGem.Substrates;
using Barbatos.SecsGem.Material;
using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.ControlPrograms;
using Barbatos.SecsGem.DataSets;
using Barbatos.SecsGem.ItemTransfer;
using Barbatos.SecsGem.ProcessDefinitions;
using Barbatos.SecsGem.Recipes;
using Barbatos.SecsGem.Subsystems;
using Barbatos.SecsGem.WaferMap;
using Microsoft.Extensions.DependencyInjection;

namespace PackageSmokeTest;

/// <summary>
/// One report, declared the way a consumer declares one: an attribute out of the mapper package
/// and nothing else. Whether the source generator wrote a contract for it is a check of its own.
/// </summary>
[SecsMessage(6, 11, Name = "EventReportSend")]
public sealed class ChamberReport
{
    /// <summary>Gets or sets the collection event.</summary>
    public uint Ceid { get; set; }

    /// <summary>Gets or sets the reading the event carries.</summary>
    public ChamberReading Reading { get; set; } = new();
}

/// <summary>
/// A type with no attribute at all, reached only through <see cref="ChamberReport.Reading"/>. The
/// generator is supposed to follow a property into it, so it is worth asserting on its own.
/// </summary>
public sealed class ChamberReading
{
    /// <summary>Gets or sets the variable name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the value.</summary>
    public double Value { get; set; }
}

/// <summary>
/// Uses Barbatos.SecsGem the way somebody who has never seen this repository uses it: through
/// <c>PackageReference</c>, restored from packed <c>.nupkg</c> files.
/// </summary>
/// <remarks>
/// <para>
/// Everything else here is wired with <c>ProjectReference</c>, which answers "does the code work"
/// and says nothing about whether the packages do. The two packaging faults found so far - a
/// symbol package NuGet refused to create, and a dependency the foundation package was not allowed
/// to have - were both invisible to a few thousand passing tests, and both obvious the moment
/// somebody looked at what had actually been packed.
/// </para>
/// <para>
/// Every check runs even after one fails, so a single run reports everything that is wrong rather
/// than the first thing.
/// </para>
/// </remarks>
internal static class Program
{
    private static int failures;

    private static async Task<int> Main()
    {
        Console.WriteLine($"Barbatos.SecsGem package smoke test on {RuntimeInformation.FrameworkDescription}");
        Console.WriteLine();

        await Run("core: a tree survives encode and decode", CoreRoundTripAsync).ConfigureAwait(false);
        await Run("core: the packaged assembly pulls in no container", NoContainerInCoreAsync).ConfigureAwait(false);
        await Run("spokes: one AddSecsXxx() per format is the whole wiring", HubThroughSpokesAsync).ConfigureAwait(false);
        await Run("generator: the analyzer package wrote a contract", GeneratedContractAsync).ConfigureAwait(false);
        await Run("catalog: the embedded table came out of the package", CatalogAsync).ConfigureAwait(false);
        await Run("gem + hsms: the container resolves the equipment", GemResolvesAsync).ConfigureAwait(false);
        await Run("gem: the host side resolves on a builder of its own", GemHostResolvesAsync).ConfigureAwait(false);
        await Run("wafermap: stream 12 resolves at both ends without the gem package", WaferMapResolvesAsync).ConfigureAwait(false);
        await Run("datasets: stream 13 is one type at both ends, and a large program goes by it", DataSetsResolveAsync).ConfigureAwait(false);
        await Run("subsystems: stream 18 is asked by one end and answered by the other", SubsystemsResolveAsync).ConfigureAwait(false);
        await Run("controlprograms: stream 8 resolves from one registration, and either end fetches a program", ControlProgramsResolveAsync).ConfigureAwait(false);
        await Run("itemtransfer: stream 21 moves a file whole and in parts, and one end may delete", ItemTransferResolvesAsync).ConfigureAwait(false);
        await Run("recipes: stream 15 is one type at both ends, and a recipe is there after a restart", RecipesResolveAsync).ConfigureAwait(false);
        await Run("process definitions: stream 19 answers through what the container holds", ProcessDefinitionsResolveAsync).ConfigureAwait(false);
        await Run("transfer stores: two packages keep what a host sent, and find it again", DurableTransferStoresAsync).ConfigureAwait(false);
        await Run("gem: four stores survive a restart, and a run's results do not", DurableProcessProgramStoresAsync).ConfigureAwait(false);
        await Run("material: stream 3 resolves at both ends, which declare different messages", MaterialResolvesAsync).ConfigureAwait(false);
        await Run("objects: stream 14 declares its primaries only when this end has objects", ObjectServicesResolveAsync).ConfigureAwait(false);
        await Run("carriers: E87 declares both halves, and the state machine refuses", CarriersResolveAsync).ConfigureAwait(false);
        await Run("carriers + substrates: E87 and E90 in one machine, both answering stream 14", CarriersAndSubstratesComposeAsync).ConfigureAwait(false);
        await Run("controljobs: E94 answers S16F27 and stream 14, beside E87 and E90", ControlJobsResolveAsync).ConfigureAwait(false);
        await Run("processjobs: E40 answers stream 16 and all four standards answer stream 14", ProcessJobsResolveAsync).ConfigureAwait(false);
        await Run("materialflow: a verified slot map turns into substrates by itself", MaterialFlowResolvesAsync).ConfigureAwait(false);
        await Run("materialflow: a stopped process job settles the lot it was running", ProcessJobFlowResolvesAsync).ConfigureAwait(false);
        await Run("performancetracking: E116 accounts for a module's time and refuses to be told its state", PerformanceTrackingResolvesAsync).ConfigureAwait(false);
        await Run("objects: S2F49 commands one object, beside GEM's own stream 2", EnhancedServicesResolveAsync).ConfigureAwait(false);
        await Run("productivity: E10's buckets add up and E79's four factors multiply out", ProductivityResolvesAsync).ConfigureAwait(false);
        await Run("performanceflow: a shift driven through E116 lands in E10 with no code between", PerformanceFlowResolvesAsync).ConfigureAwait(false);
        await Run("materialflow: a control job waits for its carriers and starts on the last one", ControlJobCarrierResolvesAsync).ConfigureAwait(false);
        await Run("materialflow: a stop reaches the process jobs of a control job, which ends when they have", ControlJobProcessResolvesAsync).ConfigureAwait(false);
        await Run("state: six state machines written down, read back, and honest about the outage", StateSurvivesARestartAsync).ConfigureAwait(false);

        Console.WriteLine();

        if (failures == 0)
        {
            Console.WriteLine("all checks passed");
            return 0;
        }

        Console.WriteLine($"{failures} check(s) failed");
        return 1;
    }

    private static async Task Run(string what, Func<Task> check)
    {
        try
        {
            await check().ConfigureAwait(false);
            Console.WriteLine($"  ok    {what}");
        }
        catch (Exception exception)
        {
            failures++;
            Console.WriteLine($"  FAIL  {what}");
            Console.WriteLine($"        {exception.GetType().Name}: {exception.Message}");
        }
    }

    private static void Assert(bool condition, string whatWentWrong)
    {
        if (!condition)
        {
            throw new InvalidOperationException(whatWentWrong);
        }
    }

    /// <summary>The item model and the binary codec, with no container and no socket in sight.</summary>
    private static Task CoreRoundTripAsync()
    {
        using var message = new SecsMessage(6, 11, replyExpected: true)
        {
            Name = "EventReportSend",
            Item = SecsItem.L(
                SecsItem.U4(1u),
                SecsItem.U4(7_001u),
                SecsItem.L(SecsItem.A("PRESSURE"), SecsItem.F8(1013.25))),
        };

        var writer = new ArrayBufferWriter<byte>();
        message.Item!.EncodeTo(writer);

        using var decoded = SecsItem.Decode(writer.WrittenMemory);

        // Whose memory it was belongs to the next message now, and reading it says so.
        var released = SecsItem.Decode(SecsItem.U4(7u).ToByteArray(), new SecsCodecOptions { PooledPayloadThreshold = 1 });

        released.Dispose();

        try
        {
            _ = released.FirstValue<uint>();
            Assert(false, "an item was read after its memory went back");
        }
        catch (ObjectDisposedException)
        {
        }

        Assert(decoded.Equals(message.Item), "the decoded tree is not equal to the encoded one");
        Assert(decoded[1].FirstValueOrDefault<uint>() == 7_001u, "the CEID did not survive the round trip");
        Assert(decoded[2][0].GetString() == "PRESSURE", "the variable name did not survive the round trip");

        return Task.CompletedTask;
    }

    /// <summary>
    /// The rule this repository states about its foundation package, checked against the assembly
    /// a consumer actually restored rather than the one built here.
    /// </summary>
    private static Task NoContainerInCoreAsync()
    {
        var core = typeof(SecsItem).Assembly;

        Assert(
            string.Equals(core.GetName().Name, "Barbatos.SecsGem.Core", StringComparison.Ordinal),
            $"SecsItem came from {core.GetName().Name}, so this check is looking at the wrong assembly");

        var offenders = core.GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .Where(name => name.StartsWith("Microsoft.Extensions.", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert(offenders.Length == 0, $"the packaged core assembly references {string.Join(", ", offenders)}");

        return Task.CompletedTask;
    }

    /// <summary>
    /// No <c>AddSecsSerialization()</c>: each spoke registers the hub it plugs into, so four calls
    /// give five formats and one registry.
    /// </summary>
    private static async Task HubThroughSpokesAsync()
    {
        await using var provider = new ServiceCollection()
            .AddSecsSml()
            .AddSecsJson()
            .AddSecsXml()
            .AddSecsIni()
            .BuildServiceProvider();

        var registry = provider.GetRequiredService<ISecsFormatRegistry>();
        var ids = registry.Formats.Select(descriptor => descriptor.Id).Order(StringComparer.Ordinal).ToArray();
        var expected = new[] { "ini", "json", "secs2", "sml", "xml" };

        Assert(
            ids.SequenceEqual(expected, StringComparer.Ordinal),
            $"the registry holds [{string.Join(", ", ids)}] rather than the five expected formats");

        var transcoder = provider.GetRequiredService<SecsTranscoder>();
        var (json, report) = await transcoder
            .TranscodeTextAsync(SecsFormatIds.Sml, "S1F1 W .", SecsFormatIds.Json)
            .ConfigureAwait(false);

        Assert(report.MessageCount == 1, $"sml -> json carried {report.MessageCount} message(s)");

        var back = await transcoder.ReadTextAsync(SecsFormatIds.Json, json).ConfigureAwait(false);

        try
        {
            Assert(back.Count == 1, $"reading the json back gave {back.Count} message(s)");
            Assert(back[0].S == 1 && back[0].F == 1, $"S1F1 came back as S{back[0].S}F{back[0].F}");
            Assert(back[0].ReplyExpected, "the W bit was lost on the way through json");
        }
        finally
        {
            foreach (var message in back)
            {
                message.Dispose();
            }
        }
    }

    /// <summary>
    /// The generator travels as content under <c>analyzers/dotnet/cs</c>, which is the one part of
    /// the packaging a <c>ProjectReference</c> build never exercises.
    /// </summary>
    /// <remarks>
    /// <c>SecsSerializer</c> falls back to reflection when no generated contract exists, so
    /// serializing would succeed either way. Asking the generated resolver directly is the only
    /// way to find out whether the analyzer ran at all.
    /// </remarks>
    private static Task GeneratedContractAsync()
    {
        Assert(
            SecsTypeInfoResolver.Generated.Contains(typeof(ChamberReport)),
            "no generated contract for ChamberReport: the compiler did not load the analyzer from analyzers/dotnet/cs");

        Assert(
            SecsTypeInfoResolver.Generated.Contains(typeof(ChamberReading)),
            "no generated contract for ChamberReading, so the generator did not follow a property into an unattributed type");

        var report = new ChamberReport
        {
            Ceid = 7_001u,
            Reading = new ChamberReading { Name = "PRESSURE", Value = 1013.25 },
        };

        using var item = SecsSerializer.Serialize(report);
        var round = SecsSerializer.Deserialize<ChamberReport>(item);

        Assert(round is not null, "deserializing gave null");
        Assert(round!.Ceid == 7_001u, $"the CEID came back as {round.Ceid}");
        Assert(
            string.Equals(round.Reading.Name, "PRESSURE", StringComparison.Ordinal),
            $"the nested reading came back as '{round.Reading.Name}'");

        using var fromAttribute = SecsSerializer.ToMessage(report);

        Assert(
            fromAttribute.S == 6 && fromAttribute.F == 11,
            $"[SecsMessage(6, 11)] produced S{fromAttribute.S}F{fromAttribute.F}");

        return Task.CompletedTask;
    }

    /// <summary>The reference table is an embedded resource, so it travels inside the assembly.</summary>
    private static Task CatalogAsync()
    {
        Assert(
            SecsCatalog.Messages.Count >= 500,
            $"the catalogue loaded {SecsCatalog.Messages.Count} messages, so the embedded resource is truncated or missing");

        Assert(SecsCatalog.NameOf(6, 11) is not null, "S6F11 has no name in the catalogue");

        using var message = new SecsMessage(6, 11, replyExpected: true);
        var described = message.Describe();

        Assert(
            described.StartsWith("S6F11 W ", StringComparison.Ordinal),
            $"Describe() returned '{described}'");

        // The structures and the item dictionary are two sections of the packed resource, and this
        // needs both: the nesting comes from one and the format RPTID may take from the other.
        Assert(message.Catalogued()!.FindMismatch(message) is not null, "an S6F11 with no body fits its structure");

        using var flat = new SecsMessage(6, 11, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U4(1), SecsItem.U4(100), SecsItem.L(SecsItem.U4(7))),
        };

        var mismatch = flat.Catalogued()!.FindMismatch(flat);

        Assert(
            mismatch == "item 3.1 is a U4 where the list {RPTID,{*V}} belongs",
            $"a flat S6F11 reported '{mismatch}'");

        Assert(
            SecsCatalog.TryGetStream(6, out var six) && six!.ConfirmedCount > 0,
            "stream 6 reports no confirmed message");

        Assert(
            SecsCatalog.TryGetDataItem("GRANT", out var grant)
                && grant!.AreCodesConfirmed
                && grant.Streams.Contains((byte)3)
                && grant.Formats.Contains(SecsFormat.Binary),
            "GRANT did not survive the packed resource");

        return Task.CompletedTask;
    }

    /// <summary>
    /// The deepest dependency graph in the stack - Gem on Hsms on Core, plus the options, logging
    /// and hosting abstractions - resolved from a container the consumer brought itself.
    /// </summary>
    private static async Task GemResolvesAsync()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddGemEquipment(
                model => model
                    .AddStatusVariable(1u, "Pressure", () => SecsItem.F8(1013.25))
                    .AddDataVariable(2u, "CarrierID")
                    .AddEvent(1_000u, "ProcessStart")
                    .AddStandardConstant(100u, GemStandardConstant.OverWriteSpool)
                    .AddStandardConstant(101u, GemStandardConstant.TimeFormat)
                    .AddMessageRecognitionEvent(3_200u)
                    .AddConstantChangeEvent(3_201u, 20u)
                    .AddProcessProgramChangeEvent(3_202u, 21u, 22u)
                    .AddReport(5_000u, 1u),
                runAsHostedService: false)

            // Both halves of stream 7, which is also the check that the two opt-in capabilities
            // can be registered together: they share S7F17, S7F19 and S7F33, and a stream and
            // function may be declared only once, so an overlap would throw while the router was
            // built.
            .AddGemProcessPrograms()
            .AddGemFormattedProcessPrograms()
            .AddGemProcessCapabilities(new GemProcessCapabilities(
                "M",
                "1",
                [new GemProcessCommandSpecification(12, "SETPOINT", [new("LEVEL", GemProcessParameterKind.Numeric) { UpperLimit = 400 }])]))
            .AddGemProcessMatrix()
            .AddGemTerminal()
            .AddGemTraces()
            .AddGemDataReports()
            .AddGemLimits()

            // E5's own stream 2 capability, which the stream 2 chapter added. Registered here as
            // well as declared, so this file exercises the extension method and not only the list.
            .AddGemServicePrograms()
            .AddGemSpooling();

        await using var provider = services.BuildServiceProvider();

        var equipment = provider.GetRequiredService<GemEquipment>();

        Assert(equipment.Model.Constants[100u].Write!(SecsItem.Boolean(true)), "OverWriteSpool was refused");
        Assert(provider.GetRequiredService<IGemSpool>().Overflow is GemSpoolOverflowPolicy.DiscardOldest, "OverWriteSpool did not reach the spool");

        // There is no host to tell, and the variables know all the same.
        Assert(!await equipment.RecognizeMessageAsync() && equipment.UnrecognizedMessages.Count == 0, "a message nobody sent was recognised");
        Assert(!await equipment.ReportConstantChangeAsync(100u), "a constant change was reported to nobody");
        Assert(!await equipment.ReportProcessProgramChangeAsync("ETCH-7", GemProcessProgramChange.Edited), "a program change was reported to nobody");
        Assert(equipment.Model.Variables[20u].Read().Equals(SecsItem.U4(100u)), "ECIDChange was not the constant");
        Assert(equipment.Model.Variables[22u].Read().Equals(SecsItem.U1(2)), "PPChangeStatus was not 2");

        // An event with its own value, and nobody to tell.
        Assert(
            !await equipment.TriggerEventAsync(1_000u, new Dictionary<uint, Func<SecsItem>> { [2u] = () => SecsItem.A("FOUP-7") }),
            "an event was reported to nobody");
        Assert(equipment.Model.Variables[2u].Read().Equals(SecsItem.L()), "a data variable without a reader had a value");

        Assert(equipment.Model.Constants[101u].Write!(SecsItem.U1((byte)SecsTimeFormat.Extended)), "TimeFormat 2 was refused");
        Assert(equipment.Model.Constants[101u].Read().Equals(SecsItem.U1(2)), "TimeFormat was not 2");
        Assert(SecsTime.TryParse(SecsTime.Format(DateTimeOffset.UnixEpoch, SecsTimeFormat.Extended), out var epoch) && epoch == DateTimeOffset.UnixEpoch, "a time did not come back");

        equipment.SelectSpooledMessages([(6, 11)]);
        Assert(equipment.SpooledMessages.Count == 1, "the machine's own spooling selection did not replace the default");

        Assert(GemEquipment.HandledMessages.Count > 0, "the equipment declares no handled messages");
        Assert(equipment.Model.Variables.Count > 0, "the model has no variables");

        var router = provider.GetRequiredService<ISecsMessageRouter>();

        Assert(
            router.TryGetHandler(1, 13, out _),
            "the router has no handler for S1F13, so the equipment's handled messages never reached the routing table");

        // Every list of stream 7, and nothing served that this library had wrong before.
        foreach (var (stream, function) in GemEquipment.ProcessProgramMessages
            .Concat(GemEquipment.SharedProcessProgramMessages)
            .Concat(GemEquipment.FormattedProcessProgramMessages)
            .Concat(GemEquipment.ProcessProgramVerificationMessages)
            .Concat(GemEquipment.ProcessCapabilitiesMessages))
        {
            Assert(
                router.TryGetHandler(stream, function, out _),
                $"S{stream}F{function} is declared and never reached the routing table");
        }

        Assert(!router.TryGetHandler(7, 41, out _), "S7F41 is declared, and this library does not serve it");

        Assert(
            provider.GetRequiredService<IGemProcessProgramVerifier>() is GemCapabilityVerifier verifier
                && verifier.Verify(new GemFormattedProcessProgram("R", "M", "1", [new(12, [350.5])])).IsAccepted
                && verifier.Verify(new GemFormattedProcessProgram("R", "M", "1", [new(12, [401])])).Errors
                    is [{ Code: GemProcessProgramErrorCode.InvalidParameter, CommandNumber: 1 }],
            "the packed verifier does not hold a program against the capabilities");

        // S1F9 is the last row of stream 1 and went in five chapters after the gapless sweep left
        // it out, so the packaged routing table is where its absence would show first.
        foreach (var (stream, function) in new[] { ((byte)6, (byte)7), ((byte)6, (byte)17), ((byte)6, (byte)21), ((byte)1, (byte)9) })
        {
            Assert(
                GemEquipment.HandledMessages.Contains((stream, function)),
                $"the equipment does not declare S{stream}F{function}");

            Assert(
                router.TryGetHandler(stream, function, out _),
                $"S{stream}F{function} is declared and never reached the routing table");
        }

        Assert(
            GemHost.HandledMessages.Contains(((byte)6, (byte)9)),
            "the host does not declare S6F9, the event report with a form code");

        // S6F25 is in the recipes' package, S6F27 is a trace's report for the host, and S6F29 asks a
        // machine for one where AddGemDataReports was called.
        Assert(
            !GemEquipment.HandledMessages.Concat(GemHost.HandledMessages).Contains(((byte)6, (byte)25)),
            "S6F25 is declared, and this package does not serve it");
        Assert(
            GemHost.HandledMessages.Contains(((byte)6, (byte)27)) && !GemEquipment.HandledMessages.Contains(((byte)6, (byte)29)),
            "S6F27 and S6F29 are not where they belong");

        using (var filed = new SecsMessage(6, 8, replyExpected: false)
        {
            Item = SecsItem.L(
                SecsItem.U4(41),
                SecsItem.U4(1_000),
                SecsItem.L(SecsItem.L(SecsItem.A("Chamber"), SecsItem.L(SecsItem.L(SecsItem.A("Pressure"), SecsItem.U1(5)))))),
        })
        {
            Assert(
                GemHost.ReadDiscreteData(filed) is { DataId: 41, DataSets: [{ Id: "Chamber", Values: [{ Name: "Pressure" }] }] },
                "the packed host does not read S6F8");
        }

        // The material and process program matrix: every message routed, and something to answer from.
        foreach (var (stream, function) in GemEquipment.ProcessMatrixMessages)
        {
            Assert(
                router.TryGetHandler(stream, function, out _),
                $"S{stream}F{function} is declared and never reached the routing table");
        }

        // And the same questions from this end, which need nothing registered.
        var unasked = provider.GetRequiredService<GemEquipment>().HostProcessPrograms;
        var refused = false;

        try
        {
            await unasked.FindForMaterialAsync("LOT-1").ConfigureAwait(false);
        }
        catch (SecsException)
        {
            refused = true;
        }

        Assert(refused, "a machine with no host said that its host has no program for a lot");

        // What a question ends with when the far end will not answer it, out of the packed Core.
        using var question = new SecsMessage(7, 5);
        var no = new SecsRefusedException(SecsRefusal.UnrecognizedFunction, question);

        Assert(
            no is SecsException && ReferenceEquals(no.SecsMessage, question) && no.Message.Contains("S9F5", StringComparison.Ordinal),
            $"the packed refusal does not say what it is: {no.Message}");

        Assert(
            provider.GetService<IGemProcessMatrix>() is not null,
            "the matrix did not resolve from the packaged assembly");

        // Stream 2, which the stream 2 chapter finished. The counts are here rather than only in
        // the test suite because a ProjectReference build resolves these from bin/ and cannot see
        // a packaging mistake - which is how five chapters running this file caught a declaration
        // that never left the package.
        Assert(
            GemEquipment.ServiceProgramMessages.Count == 6,
            $"the equipment declares {GemEquipment.ServiceProgramMessages.Count} service program message(s), not six");

        Assert(
            GemEquipment.SpoolMessages.Count == 3,
            $"the equipment declares {GemEquipment.SpoolMessages.Count} spool message(s), not three");

        Assert(
            GemEquipment.TraceMessages.Count == 3,
            $"the equipment declares {GemEquipment.TraceMessages.Count} trace message(s), not three");

        Assert(
            GemEquipment.SpoolableMessages.Count == 10,
            $"the equipment says {GemEquipment.SpoolableMessages.Count} message(s) can be spooled, not ten");

        Assert(
            GemEquipment.DataReportMessages.Count == 8
                && GemEquipment.DataReportMessages.All(one => router.TryGetHandler(one.Stream, one.Function, out _)),
            "the packed equipment does not serve the eight messages about data reports");

        // S5F13 is the host's to send, so it is answered and never held.
        Assert(
            GemEquipment.HandledMessages.Contains(((byte)5, (byte)13))
                && !GemEquipment.SpoolableMessages.Contains(((byte)5, (byte)13)),
            "the packed equipment has S5F13 the wrong way round");

        // Opt-in, which is what keeping them out of HandledMessages is for: a stream and function
        // may be declared only once, so an overlap would throw while the router was being built.
        foreach (var declared in GemEquipment.ServiceProgramMessages.Concat(GemEquipment.SpoolMessages))
        {
            Assert(
                !GemEquipment.HandledMessages.Contains(declared),
                $"S{declared.Stream}F{declared.Function} is declared twice over");

            Assert(
                router.TryGetHandler(declared.Stream, declared.Function, out _),
                $"S{declared.Stream}F{declared.Function} was registered and never reached the routing table");
        }

        Assert(
            provider.GetService<IGemServiceProgramStore>() is not null,
            "AddGemServicePrograms registered no store");

        // Three of stream 2's singles, which a packed build has to declare too.
        foreach (var (stream, function) in new[] { ((byte)2, (byte)19), ((byte)2, (byte)27), ((byte)2, (byte)39) })
        {
            Assert(
                GemEquipment.HandledMessages.Contains((stream, function)),
                $"the equipment does not declare S{stream}F{function}");

            Assert(
                router.TryGetHandler(stream, function, out _),
                $"S{stream}F{function} is declared and never reached the routing table");
        }

        Assert(
            router.TryGetHandler(7, 3, out _) && router.TryGetHandler(7, 23, out _),
            "the router is missing one half of stream 7, so an opt-in capability did not declare its messages");

        Assert(
            router.TryGetHandler(10, 3, out _) && router.TryGetHandler(10, 9, out _),
            "the router is missing terminal services, so AddGemTerminal did not declare its messages");

        Assert(
            router.TryGetHandler(2, 23, out _),
            "the router has no handler for S2F23, so AddGemTraces did not declare it");

        Assert(
            router.TryGetHandler(2, 45, out _) && router.TryGetHandler(2, 47, out _),
            "the router is missing limits monitoring, so AddGemLimits did not declare its messages");

        // A limit is a threshold with a deadband, and one that cannot be a limit is refused where
        // it is written.
        var limit = new GemVariableLimit(1, 900d, 1_100d);

        Assert(limit.SideOf(1_100d, false) == true, "reaching the upper number should be above the limit");
        Assert(limit.SideOf(1_000d, true) == true, "a value in the deadband should stay on the side it was on");

        try
        {
            _ = new GemVariableLimit(2, 1_100d, 900d);
            Assert(false, "an upper below its lower was accepted as a limit");
        }
        catch (ArgumentOutOfRangeException)
        {
            // Expected.
        }

        var terminal = (GemInMemoryTerminal)provider.GetRequiredService<IGemTerminal>();

        Assert(
            await terminal.DisplayAsync(new GemTerminalMessage(0, ["from the package"]), CancellationToken.None)
                .ConfigureAwait(false) == GemTerminalAcknowledgement.Accepted,
            "the in-memory terminal refused a message");

        Assert(terminal.Displayed.Count == 1, $"the terminal kept {terminal.Displayed.Count} message(s)");

        var formatted = new GemFormattedProcessProgram(
            "RECIPE-7",
            "BRBTOS",
            "1.0.0",
            [new GemProcessProgramCommand(12, ["SETPOINT", "350.0"])]);

        var store = provider.GetRequiredService<IGemFormattedProcessProgramStore>();

        Assert(
            await store.SaveAsync(formatted, CancellationToken.None).ConfigureAwait(false)
                == GemProcessProgramAcknowledgement.Accepted,
            "the formatted store refused a program it should have taken");

        var read = await store.LoadAsync("RECIPE-7", CancellationToken.None).ConfigureAwait(false);

        Assert(read is not null, "the formatted store lost the program it had just accepted");
        Assert(read!.Commands.Count == 1, $"the program came back with {read.Commands.Count} command(s)");
        Assert(read.Commands[0].Code == 12, $"CCODE came back as {read.Commands[0].Code}");
    }

    /// <summary>
    /// The host half of the GEM package, which needs a container of its own.
    /// </summary>
    /// <remarks>
    /// Not the same <c>ServiceCollection</c> as the check above, and that is the point: both sides
    /// declare S1F1 and S1F13, the routing table refuses a pair twice, and one process answering as
    /// both ends of one link is not a thing E30 describes. Two connections means two builders.
    /// </remarks>
    private static async Task GemHostResolvesAsync()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddGemHost(configure: options => options.AcceptCommunications = true)
            .AddGemHostProcessPrograms()
            .AddGemHostFormattedProcessPrograms()
            .AddGemHostProcessMatrix();

        await using var provider = services.BuildServiceProvider();

        var host = provider.GetRequiredService<GemHost>();
        var router = provider.GetRequiredService<ISecsMessageRouter>();

        Assert(!host.IsCommunicating, "a host that has not established communications says it has");
        Assert(GemHost.HandledMessages.Count > 0, "the host declares no messages");

        foreach (var (stream, function) in GemHost.HandledMessages)
        {
            Assert(
                router.TryGetHandler(stream, function, out _),
                $"the router has no handler for S{stream}F{function}, so AddGemHost did not declare it");
        }

        // The half of stream 7 a machine asks its host, and nothing of what only a host asks.
        foreach (var (stream, function) in GemHost.ProcessProgramMessages
            .Concat(GemHost.FormattedProcessProgramMessages)
            .Concat(GemHost.SharedProcessProgramMessages)
            .Concat(GemHost.ProcessMatrixMessages))
        {
            Assert(
                router.TryGetHandler(stream, function, out _),
                $"the host keeps programs and has no handler for S{stream}F{function}");
        }

        Assert(!router.TryGetHandler(7, 17, out _), "S7F17 is only ever asked of a machine, and the host declares it");
        Assert(
            provider.GetService<IGemProcessProgramStore>() is not null
                && provider.GetService<IGemFormattedProcessProgramStore>() is not null
                && provider.GetService<IGemProcessMatrix>() is not null,
            "the host's programs did not resolve from the packaged assembly");

        // S2F42 read whole, from the packed assembly: two codes are successes and a refusal can
        // name the parameter it was about.
        var later = new GemHostCommandResult { Acknowledgement = GemHostCommandAcknowledgement.CompletionLater };
        var refused = new GemHostCommandResult
        {
            Acknowledgement = GemHostCommandAcknowledgement.InvalidParameter,
            Faults = [new GemCommandParameterFault("LOTID", GemCommandParameterAcknowledgement.IllegalValue)],
        };

        Assert(later.IsAccepted && !refused.IsAccepted, "HCACK 4 is a success and HCACK 3 is not");
        Assert((byte)GemCommandParameterAcknowledgement.UnknownName == 1, "CPACK's table starts at 1");
    }

    /// <summary>
    /// The wafer map package, which is the one that depends on Hsms without depending on Gem.
    /// </summary>
    /// <remarks>
    /// That independence is a packaging claim, not a code one: a consumer that references this
    /// package and never references Gem has to be able to map wafers, and a stray dependency in
    /// the <c>.nuspec</c> would be invisible to every test in the repository. Both ends go in one
    /// container here because stream 12 gives them no pair in common - except S12F19, which is why
    /// the host end gets a builder of its own.
    /// </remarks>
    private static async Task WaferMapResolvesAsync()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddWaferMapEquipment();

        await using var provider = services.BuildServiceProvider();

        _ = provider.GetRequiredService<WaferMapEquipment>();

        var router = provider.GetRequiredService<ISecsMessageRouter>();

        Assert(
            router.TryGetHandler(12, 19, out _),
            "the router has no handler for S12F19, so AddWaferMapEquipment did not declare it");

        Assert(
            !router.TryGetHandler(12, 1, out _),
            "the equipment claimed S12F1, which is a message it is the one that sends");

        var hostServices = new ServiceCollection();

        hostServices
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddWaferMapHost();

        await using var hostProvider = hostServices.BuildServiceProvider();

        _ = hostProvider.GetRequiredService<WaferMapHost>();

        var hostRouter = hostProvider.GetRequiredService<ISecsMessageRouter>();

        Assert(WaferMapHost.HandledMessages.Count == 10, $"the host declares {WaferMapHost.HandledMessages.Count} message(s), not ten");

        foreach (var (stream, function) in WaferMapHost.HandledMessages)
        {
            Assert(
                hostRouter.TryGetHandler(stream, function, out _),
                $"the router has no handler for S{stream}F{function}, so AddWaferMapHost did not declare it");
        }

        // And the store out of the packaged assembly actually holds a map, and gives out its positions alone.
        var maps = hostProvider.GetRequiredService<IWaferMapStore>();

        Assert(
            await maps.SaveSetupAsync(
                new WaferMapSetup { MaterialId = "W01", NullBinCode = 0, RowCount = 1, ColumnCount = 3 },
                CancellationToken.None).ConfigureAwait(false) == WaferMapSetupAcknowledgement.Accepted,
            "the in-memory store refused a setup it should have taken");

        Assert(
            await maps.SavePointDataAsync(
                new WaferMapPointData
                {
                    MaterialId = "W01",
                    Points =
                    [
                        new WaferMapPoint
                        {
                            Position = new WaferMapPosition(0, 0),
                            Bins = new byte[] { 1, 0, 2 },
                        },
                    ],
                },
                CancellationToken.None).ConfigureAwait(false) == WaferMapDataAcknowledgement.Accepted,
            "the in-memory store refused a map it should have taken");

        var positions = await maps.LoadPointDataAsync(
            new WaferMapDataRequest { MaterialId = "W01", BinSelection = WaferMapBinSelection.WithoutBins },
            CancellationToken.None).ConfigureAwait(false);

        Assert(positions is not null, "the store lost the map it had just accepted");
        Assert(positions!.Points.Count == 3, $"three bins are three positions: {positions.Points.Count} came back");
        Assert(positions.Points[2].Position.X == 2, $"the third position came back at X {positions.Points[2].Position.X}");
        Assert(positions.Points[2].Bins.IsEmpty, "positions were asked for alone and came back with bins");
    }

    /// <summary>
    /// The data set package, which has one kind of end as well.
    /// </summary>
    /// <remarks>
    /// Restored from the <c>.nupkg</c>, because the bytes of a data set are kept by source that is linked into
    /// two packages, and because a table needs the objects package that this one brings along.
    /// </remarks>
    private static async Task DataSetsResolveAsync()
    {
        var (active, passive) = InMemorySecsTransport.CreatePair();
        var kept = new DataSetInMemoryStore();
        var sent = new DataSetInMemoryStore();

        kept.Put(new DataSet { Name = "LOG", Content = DataSetContent.FromRecords(["one", "", "three"]) });
        sent.Put(new DataSet { Name = "ETCH-7", Kind = DataSetKind.ProcessProgram, Content = DataSetContent.From(new byte[200_000]) });

        await using var machine = Build(passive, kept);
        await using var host = Build(active, sent);

        var hostLink = host.GetRequiredService<HsmsConnection>();
        var machineLink = machine.GetRequiredService<HsmsConnection>();
        var router = machine.GetRequiredService<ISecsMessageRouter>();

        Assert(DataSetPeer.HandledMessages.Count == 9, $"an end declares {DataSetPeer.HandledMessages.Count} message(s), not nine");
        Assert(
            DataSetPeer.HandledMessages.Concat(DataTablePeer.HandledMessages).All(one => router.TryGetHandler(one.Stream, one.Function, out _)),
            "the router lacks a handler that AddDataSets or AddDataTables should have declared");

        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var running = Task.WhenAll(hostLink.RunAsync(stop.Token), machineLink.RunAsync(stop.Token));

        while (!hostLink.IsSelected || !machineLink.IsSelected)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(5), stop.Token).ConfigureAwait(false);
        }

        var peer = host.GetRequiredService<DataSetPeer>();
        var log = await peer.ReceiveAsync("LOG", cancellationToken: stop.Token).ConfigureAwait(false);

        Assert(
            log.DataSet is { Content: { RecordType: DataSetRecordType.Discrete, RecordCount: 3, Length: 8 } },
            $"the log came back as {log.Acknowledgement}");

        // Offered, and then fetched by the other end in the background.
        var arrived = new TaskCompletionSource<DataSetReceivedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);

        machine.GetRequiredService<DataSetPeer>().Received += (_, args) => arrived.TrySetResult(args);

        var offered = await peer.OfferProgramAsync("ETCH-7", cancellationToken: stop.Token).ConfigureAwait(false);

        Assert(offered == LargeProcessProgramAcknowledgement.Accepted, $"the program was refused with {offered}");

        var came = await arrived.Task.WaitAsync(stop.Token).ConfigureAwait(false);

        Assert(
            came is { IsSaved: true, Kind: DataSetKind.ProcessProgram } && kept.List().Any(static one => one is { Name: "ETCH-7", Length: 200_000 }),
            "the program did not arrive");

        var count = 0;
        var table = await host.GetRequiredService<DataTablePeer>()
            .RequestAsync(new DataTableRequest { Type = "SLOTS", Id = "1" }, found => count = found.Rows.Count, stop.Token)
            .ConfigureAwait(false);

        Assert(table.IsAccepted && count == 2, $"the table came back with {count} row(s)");

        await stop.CancelAsync().ConfigureAwait(false);
        await running.ConfigureAwait(false);

        static ServiceProvider Build(ISecsTransport transport, IDataSetStore store)
        {
            var services = new ServiceCollection();

            services.AddSecsGem().UseInMemoryTransport().AddDataSets(store).AddDataTables(new SlotTables());
            services.AddSingleton(transport);

            return services.BuildServiceProvider();
        }
    }

    /// <summary>One table of two rows, whatever it is asked for.</summary>
    private sealed class SlotTables : IDataTableService
    {
        /// <inheritdoc/>
        public ValueTask<ObjectServiceGrant> InquireAsync(uint dataId, string objectSpecification, uint length, CancellationToken cancellationToken)
            => ValueTask.FromResult(ObjectServiceGrant.Granted);

        /// <inheritdoc/>
        public ValueTask<DataTableReply> ReceiveAsync(DataTableTransfer transfer, CancellationToken cancellationToken)
            => ValueTask.FromResult(DataTableReply.Refused(new ServiceError(ServiceErrorCodes.UnsupportedOption, "read only")));

        /// <inheritdoc/>
        public ValueTask<DataTableResult> GetAsync(DataTableRequest request, CancellationToken cancellationToken)
            => ValueTask.FromResult(DataTableResult.Found(new DataTable
            {
                Type = request.Type,
                Id = request.Id,
                Columns = ["Slot"],
                Rows = [[SecsItem.U1(1)], [SecsItem.U1(2)]],
            }));
    }

    /// <summary>
    /// The control program package, which has one kind of end.
    /// </summary>
    /// <remarks>
    /// Two claims only a restore from the real <c>.nupkg</c> can check. The dependency: stream 8 is E5 and
    /// no part of E30, so a controller that never references Gem has to work. And the reply's bytes reaching
    /// the reader uncopied, which goes through Core, Hsms and this package as they were packed.
    /// </remarks>
    private static async Task ControlProgramsResolveAsync()
    {
        byte[] firmware = [0x7F, 0x45, 0x4C, 0x46];

        var (hostTransport, machineTransport) = InMemorySecsTransport.CreatePair();

        var machineServices = new ServiceCollection();

        machineServices.AddSingleton<ISecsTransport>(machineTransport);
        machineServices
            .AddSecsGem()
            .AddControlPrograms(new ControlProgramSource { BootProgram = firmware });

        var hostServices = new ServiceCollection();

        hostServices.AddSingleton<ISecsTransport>(hostTransport);
        hostServices
            .AddSecsGem()
            .AddControlPrograms();

        await using var machineProvider = machineServices.BuildServiceProvider();
        await using var hostProvider = hostServices.BuildServiceProvider();

        var router = hostProvider.GetRequiredService<ISecsMessageRouter>();

        for (byte function = 1; function <= 16; function++)
        {
            Assert(
                router.TryGetHandler(8, function, out _) == function is 1 or 3,
                $"the router is wrong about S8F{function}: an end of stream 8 answers S8F1 and S8F3 and nothing else");
        }

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var hostLink = hostProvider.GetRequiredService<HsmsConnection>();
        var machineLink = machineProvider.GetRequiredService<HsmsConnection>();
        var running = Task.WhenAll(hostLink.RunAsync(cts.Token), machineLink.RunAsync(cts.Token));

        while (!hostLink.IsSelected || !machineLink.IsSelected)
        {
            await Task.Delay(5, cts.Token).ConfigureAwait(false);
        }

        var host = hostProvider.GetRequiredService<ControlProgramPeer>();
        var arrived = Array.Empty<byte>();

        var hasBoot = await host.RequestBootProgramAsync(
            (program, _) =>
            {
                arrived = program.ToArray();

                return ValueTask.CompletedTask;
            },
            cts.Token).ConfigureAwait(false);

        Assert(hasBoot && arrived.AsSpan().SequenceEqual(firmware), $"the boot program came back as {arrived.Length} other byte(s)");
        Assert(
            !await host.RequestExecutiveProgramAsync(static (_, _) => ValueTask.CompletedTask, cts.Token).ConfigureAwait(false),
            "a machine with no executive program said it has one");

        await cts.CancelAsync().ConfigureAwait(false);

        try
        {
            await running.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // That is how the loops stop.
        }
    }

    /// <summary>
    /// The package of stream 19, which has one kind of end and two interfaces for what it answers with.
    /// </summary>
    /// <remarks>
    /// Restored from the <c>.nupkg</c>, because its conditions are compared by source that is linked into this
    /// package and into the one for objects, and because it has to work without that one.
    /// </remarks>
    private static async Task ProcessDefinitionsResolveAsync()
    {
        var (active, passive) = InMemorySecsTransport.CreatePair();

        await using var host = Build(active, static builder => builder.AddProcessDefinitions());
        await using var machine = Build(passive, static builder => builder.AddPdeLibrary(static _ => new OneElement()));

        var hostLink = host.GetRequiredService<HsmsConnection>();
        var machineLink = machine.GetRequiredService<HsmsConnection>();
        var router = machine.GetRequiredService<ISecsMessageRouter>();

        Assert(
            PdePeer.HandledMessages.Concat(PdePeer.LibraryMessages).All(one => router.TryGetHandler(one.Stream, one.Function, out _)),
            "the router lacks a handler that AddPdeLibrary should have declared");
        Assert(!router.TryGetHandler(19, 3, out _), "an end that is no machine declared that it deletes");

        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var running = Task.WhenAll(hostLink.RunAsync(stop.Token), machineLink.RunAsync(stop.Token));

        while (!hostLink.IsSelected || !machineLink.IsSelected)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(5), stop.Token).ConfigureAwait(false);
        }

        var peer = host.GetRequiredService<PdePeer>();

        foreach (var (text, count) in new[] { ("ETCH", 1), ("CLEAN", 0) })
        {
            var listing = await peer.ListAsync(
                new PdeQuery { Conditions = [new PdeCondition(PdeAttribute.Name, PdeComparison.Contains, text)], Attributes = [PdeAttribute.Name] },
                stop.Token).ConfigureAwait(false);

            Assert(listing.IsSuccessful && listing.Elements.Count == count, $"{listing.Elements.Count} elements contain {text}");
        }

        var reported = new TaskCompletionSource<PdeContainerReport>(TaskCreationOptions.RunContinuationsAsynchronously);
        peer.Reported += (_, args) => reported.TrySetResult(args.Report);

        await peer.SendAsync("C", stop.Token).ConfigureAwait(false);
        var report = await reported.Task.WaitAsync(stop.Token).ConfigureAwait(false);

        Assert(report is { ContainerId: "C", IsSuccessful: true, Result: null }, "a container that was sent was not reported as it was taken");

        await stop.CancelAsync().ConfigureAwait(false);
        await running.ConfigureAwait(false);
    }

    /// <summary>An end with one element.</summary>
    private sealed class OneElement : IPdeLibrary
    {
        public ValueTask<PdeListing> ListAsync(PdeQuery query, CancellationToken cancellationToken)
            => ValueTask.FromResult(query.Answer([new PdeDescription("U", [new PdeAttributeValue(PdeAttribute.Name, "ETCH-POLY")])]));

        public ValueTask<PdeContainer> GetAsync(IReadOnlyList<string> uids, CancellationToken cancellationToken)
            => ValueTask.FromResult(new PdeContainer { Outcomes = [] });

        public ValueTask<PdeContainer> GetHeadersAsync(IReadOnlyList<string> uids, CancellationToken cancellationToken)
            => GetAsync(uids, cancellationToken);

        public ValueTask<PdePermission> AllowAsync(string containerId, ulong size, CancellationToken cancellationToken)
            => ValueTask.FromResult(PdePermission.Granted);

        public ValueTask<PdeContainerReport> TakeAsync(string containerId, CancellationToken cancellationToken)
            => ValueTask.FromResult(new PdeContainerReport { Elements = [new PdeReceived("U")] });
    }

    /// <summary>
    /// The recipe package, which has one kind of end too.
    /// </summary>
    /// <remarks>
    /// Restored from the <c>.nupkg</c>, because the bytes of a recipe are kept by source that is linked into
    /// this package and two others, and because its errors are of the objects package that it brings along.
    /// </remarks>
    private static async Task RecipesResolveAsync()
    {
        // A number only reported to its caller is nullable: null is one nobody gave or nobody could
        // read, where nought is an empty recipe, a finished lot and no error. A package built from
        // an older source is a compile error on any of these.
        ulong?[] notGiven =
        [
            new RecipeDescriptor { Name = "Body" }.Length,
            new RecipeSpace { Reply = RecipeReply.Successful }.Bytes,
            new MaterialAtLocation { MaterialId = "LOT-1", Location = 1, Quantity = null }.Quantity,
            GemExceptionRecoveryResult.Refuse(null, "parked").ErrorCode,
            new ServiceError(null, "door open").Code,
        ];

        Assert(notGiven.All(static number => number is null), "a packed type made a number up where none was given");

        var (active, passive) = InMemorySecsTransport.CreatePair();
        var directory = Path.Combine(Path.GetTempPath(), "barbatos-smoke-recipes-" + Guid.NewGuid().ToString("N"));

        try
        {
            await using var host = Build(active, static builder => builder.AddRecipes());
            await using var machine = Build(passive, builder => builder.AddRecipeExecutor(_ => new RecipeStore(directory)));

            var hostLink = host.GetRequiredService<HsmsConnection>();
            var machineLink = machine.GetRequiredService<HsmsConnection>();
            var router = machine.GetRequiredService<ISecsMessageRouter>();

            Assert(
                RecipePeer.HandledMessages.Concat(RecipePeer.ExecutorMessages).All(one => router.TryGetHandler(one.Stream, one.Function, out _)),
                "the router lacks a handler that AddRecipeExecutor should have declared");
            Assert(!router.TryGetHandler(15, 5, out _), "a machine without recipe namespaces declared one of theirs");

            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var running = Task.WhenAll(hostLink.RunAsync(stop.Token), machineLink.RunAsync(stop.Token));

            while (!hostLink.IsSelected || !machineLink.IsSelected)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(5), stop.Token).ConfigureAwait(false);
            }

            var peer = host.GetRequiredService<RecipePeer>();
            var taken = await peer.DownloadAsync(
                new Recipe
                {
                    Specification = "PROD>../ETCH-7>",
                    Attributes = [new RecipeAttribute("Author", "smoke")],
                    Body = RecipeBody.From(new byte[200_000]),
                },
                mayOverwrite: false,
                stop.Token).ConfigureAwait(false);

            Assert(taken is { RecipeId: "../ETCH-7", Reply.IsSuccessful: true }, $"the recipe was answered with {taken.Reply}");

            var selected = await peer.SelectAsync("", [new RecipeSelection { RecipeId = "../ETCH-7" }], stop.Token).ConfigureAwait(false);

            Assert(selected.IsSuccessful, $"the recipe could not be selected: {selected}");

            var missing = await peer.UploadAsync("PROD>ETCH-8>", stop.Token).ConfigureAwait(false);

            Assert(
                missing is { Recipe: null, Reply.Errors: [{ Code: ServiceErrorCodes.UnknownObjectInstance }] },
                $"a recipe that is not there was answered with {missing.Reply}");

            await stop.CancelAsync().ConfigureAwait(false);
            await running.ConfigureAwait(false);

            using var reopened = new RecipeStore(directory);
            var found = await reopened.FindAsync("../ETCH-7").ConfigureAwait(false);

            Assert(
                found is { Attributes.Count: 1, Body: { Length: 200_000, IsText: false } } && reopened.Selected.Count == 1,
                "a second store over the same directory does not have what the first was given");
        }
        finally
        {
            try
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, recursive: true);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A smoke test that cannot tidy up after itself should not fail for it.
            }
        }
    }

    private static ServiceProvider Build(ISecsTransport transport, Action<ISecsGemBuilder> add)
    {
        var services = new ServiceCollection();

        add(services.AddSecsGem().UseInMemoryTransport());
        services.AddSingleton(transport);

        return services.BuildServiceProvider();
    }

    /// <summary>
    /// Stream 7's stores and its matrix, on a disk.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Three claims a restored <c>.nupkg</c> is the only thing that can check. That the
    /// registrations are reachable at all - they are extension methods on a builder from another
    /// package. That a <em>second</em> store over one directory answers for what the first was
    /// given. And that the <strong>extensions keep the program stores apart</strong>: both records
    /// are an identifier and a payload, so a store pointed at another's directory would otherwise
    /// serve its programs.
    /// </para>
    /// <para>
    /// A formatted program round trip also proves the codec that writes the S7F23 body is in the
    /// packed assembly, since that codec is how the record is written.
    /// </para>
    /// </remarks>
    private static async Task DurableProcessProgramStoresAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "barbatos-smoke-pp-" + Guid.NewGuid().ToString("N"));

        try
        {
            var plain = Path.Combine(root, "plain");
            var formatted = Path.Combine(root, "formatted");
            var matrixDirectory = Path.Combine(root, "matrix");

            var services = new ServiceCollection();

            services
                .AddSecsGem()
                .UseInMemoryTransport()
                .AddGemEquipment(model => model.AddStatusVariable(1, "Pressure", () => SecsItem.F8(1d), "mbar"))
                .AddGemFileProcessPrograms(plain)
                .AddGemFileFormattedProcessPrograms(formatted)
                .AddGemFileProcessMatrix(matrixDirectory);

            await using var provider = services.BuildServiceProvider();

            _ = provider.GetRequiredService<GemEquipment>();

            var programs = provider.GetRequiredService<IGemProcessProgramStore>();
            var structured = provider.GetRequiredService<IGemFormattedProcessProgramStore>();
            var matrix = provider.GetRequiredService<IGemProcessMatrix>();

            Assert(programs is GemFileProcessProgramStore, $"the plain registration produced {programs.GetType().Name}");
            Assert(structured is GemFileFormattedProcessProgramStore, $"the formatted registration produced {structured.GetType().Name}");
            Assert(matrix is GemFileProcessMatrix, $"the matrix registration produced {matrix.GetType().Name}");

            byte[] body = [0x53, 0x54, 0x45, 0x50];

            Assert(
                await programs.SaveAsync("RECIPE-7", body, CancellationToken.None).ConfigureAwait(false)
                    == GemProcessProgramAcknowledgement.Accepted,
                "the plain store refused a program");

            Assert(
                await structured.SaveAsync(
                    new GemFormattedProcessProgram("RECIPE-9", "BRBTOS-1", "1.4.2", [new(12, ["SETPOINT", "350.0"])]),
                    CancellationToken.None).ConfigureAwait(false) == GemProcessProgramAcknowledgement.Accepted,
                "the formatted store refused a program");

            Assert(
                await matrix.UpdateAsync([new("RECIPE-7", ["LOT-1"])], CancellationToken.None).ConfigureAwait(false)
                    == GemProcessProgramAcknowledgement.Accepted,
                "the matrix refused an entry");

            // The restart, as far as one process can have one.
            var reopenedPlain = new GemFileProcessProgramStore(plain);
            var reopenedFormatted = new GemFileFormattedProcessProgramStore(formatted);
            var reopenedMatrix = new GemFileProcessMatrix(matrixDirectory);

            Assert(reopenedPlain.Count == 1, $"a second plain store found {reopenedPlain.Count} program(s), not one");
            Assert(reopenedFormatted.Count == 1, $"a second formatted store found {reopenedFormatted.Count}, not one");
            Assert(
                await reopenedMatrix.FindProgramAsync("LOT-1", CancellationToken.None).ConfigureAwait(false) == "RECIPE-7",
                "a second matrix did not find the entry the first was given");

            var fetched = await reopenedPlain.LoadAsync("RECIPE-7", CancellationToken.None).ConfigureAwait(false);

            Assert(
                fetched is not null && fetched.Value.Span.SequenceEqual(body),
                "the program came back from the disk as something else");

            Assert(
                await reopenedPlain.InquireAsync("RECIPE-7", body.Length, CancellationToken.None).ConfigureAwait(false)
                    == GemProcessProgramGrant.AlreadyHave,
                "a restarted plain store did not know it already had the program");

            var program = await reopenedFormatted.LoadAsync("RECIPE-9", CancellationToken.None).ConfigureAwait(false);

            Assert(program is { Commands.Count: 1 }, "the formatted program came back without its command");
            Assert(program!.SoftwareRevision == "1.4.2", $"the revision came back as {program.SoftwareRevision}");

            // And the claim with teeth: each store finds nothing in the others' directories.
            Assert(new GemFileProcessProgramStore(formatted).Count == 0, "the plain store adopted a formatted program");
            Assert(new GemFileFormattedProcessProgramStore(plain).Count == 0, "the formatted store adopted a plain program");

            // ---------------------------------------------------------------- stream 2
            // The fourth store in this package, and the one with a judgement rather than a format:
            // the program survives and the results of a run do not, because a result is what the
            // machine produced and a restarted machine has produced nothing.
            var servicePrograms = Path.Combine(root, "service");
            var serviceServices = new ServiceCollection();

            serviceServices
                .AddSecsGem()
                .UseInMemoryTransport()
                .AddGemEquipment(model => model.AddStatusVariable(1, "Pressure", () => SecsItem.F8(1d), "mbar"))
                .AddGemFileServicePrograms(servicePrograms);

            await using var serviceProvider = serviceServices.BuildServiceProvider();

            _ = serviceProvider.GetRequiredService<GemEquipment>();

            var service = serviceProvider.GetRequiredService<IGemServiceProgramStore>();

            Assert(service is GemFileServiceProgramStore, $"the service registration produced {service.GetType().Name}");

            // The run delegate is the machine's own wiring, so the registration leaves it refusing
            // and a consumer sets it - which is the shape worth checking from a package.
            ((GemFileServiceProgramStore)service).Run = (id, body) =>
            {
                using var results = SecsItem.A($"{id}: {body.Length}");
                return GemServiceProgramRun.Completed(results);
            };

            var leakCheck = "PRINT 1"u8.ToArray();

            Assert(
                await service.SaveAsync("LEAK-CHECK", leakCheck, CancellationToken.None).ConfigureAwait(false)
                    == GemServiceProgramAcknowledgement.Accepted,
                "the service program store refused a program");

            Assert(
                await service.RunAsync("LEAK-CHECK", CancellationToken.None).ConfigureAwait(false)
                    == GemServiceProgramRunAcknowledgement.Accepted,
                "the service program store refused to run a program it holds");

            using (var results = await service.ResultsAsync("LEAK-CHECK", CancellationToken.None).ConfigureAwait(false))
            {
                Assert(results?.GetString() == "LEAK-CHECK: 7", "the results of a run came back wrong");
            }

            var reopenedService = new GemFileServiceProgramStore(servicePrograms);

            Assert(reopenedService.Count == 1, $"a second service store found {reopenedService.Count} program(s), not one");
            Assert(
                await reopenedService.LoadAsync("LEAK-CHECK", CancellationToken.None).ConfigureAwait(false) is { } kept
                    && kept.Span.SequenceEqual(leakCheck),
                "the service program came back from the disk as something else");

            Assert(reopenedService.ResultCount == 0, "a second service store restored the results of a run");
            Assert(
                await reopenedService.ResultsAsync("LEAK-CHECK", CancellationToken.None).ConfigureAwait(false) is null,
                "a restarted machine reported results of a run it never made");
        }
        finally
        {
            try
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, recursive: true);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A smoke test that cannot tidy up after itself should not fail for it.
            }
        }
    }

    /// <summary>
    /// The two stores beside the recipes' one, each over a directory of its own.
    /// </summary>
    /// <remarks>
    /// <para>
    /// One check for two packages, because what is being checked is the same claim twice:
    /// the registration is reachable from a restored <c>.nupkg</c>, and a <em>second</em> store over
    /// one directory answers for what the first was given. The second half needs two instances,
    /// which no in-memory store can be asked for, and the first half is a packaging claim in the
    /// strict sense - these are extension methods on a builder from another package.
    /// </para>
    /// <para>
    /// The mechanism under both is one compile-linked source file, so this also proves it
    /// reached both assemblies: a <c>Compile Include</c> that resolved in the repository and not
    /// in the package would build here and fail at the first record.
    /// </para>
    /// </remarks>
    private static async Task DurableTransferStoresAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "barbatos-smoke-transfer-" + Guid.NewGuid().ToString("N"));

        try
        {
            // ---------------------------------------------------------------- stream 13
            var dataSets = Path.Combine(root, "datasets");
            var dataSetServices = new ServiceCollection();

            dataSetServices
                .AddSecsGem()
                .UseInMemoryTransport()
                .AddDataSets(_ => new DataSetFileStore(dataSets));

            await using (var provider = dataSetServices.BuildServiceProvider())
            {
                _ = provider.GetRequiredService<DataSetPeer>();

                var store = provider.GetRequiredService<IDataSetStore>();

                Assert(store is DataSetFileStore, $"the file store registration produced {store.GetType().Name}");

                await store.SaveAsync(
                    new DataSet { Name = "chamber-log", Content = DataSetContent.FromRecords(["one", "two"]) },
                    CancellationToken.None).ConfigureAwait(false);
            }

            using (var reopened = new DataSetFileStore(dataSets))
            {
                var found = await reopened.GetAsync("chamber-log", CancellationToken.None).ConfigureAwait(false);

                Assert(
                    found.DataSet is { Content: { RecordCount: 2, Length: 6 } },
                    $"a second data set store answered {found.Acknowledgement} for what the first was given");
            }

            // ---------------------------------------------------------------- stream 21
            var items = Path.Combine(root, "items");
            var itemServices = new ServiceCollection();

            itemServices
                .AddSecsGem()
                .UseInMemoryTransport()
                .AddItemTransferEquipment(_ => new ItemFileStore(items, [ItemType.ReadOnly("MANUAL")]));

            await using (var provider = itemServices.BuildServiceProvider())
            {
                _ = provider.GetRequiredService<ItemTransferPeer>();

                var store = provider.GetRequiredService<IItemStore>();

                Assert(store is ItemFileStore, $"the file store registration produced {store.GetType().Name}");

                // More than one chunk, so that it is read back in pieces.
                var manual = new byte[ItemContent.ChunkSize + 1];
                manual[^1] = 7;

                var put = await ((ItemFileStore)store)
                    .PutAsync(new Item { Type = "MANUAL", Id = "../gem.pdf", Version = "3", Content = ItemContent.From(manual) }, CancellationToken.None)
                    .ConfigureAwait(false);

                Assert(put.IsAccepted, $"the store refused its own application: {put.Error}");

                using var reopened = new ItemFileStore(items, [ItemType.ReadOnly("MANUAL")]);
                var found = await reopened.GetAsync("MANUAL", "../gem.pdf", CancellationToken.None).ConfigureAwait(false);

                Assert(
                    found.Item is { Version: "3", Content.Length: ItemContent.ChunkSize + 1 } item && item.Content.Chunks[^1].Span[0] == 7,
                    $"a second item store found something else: {found}");
            }
        }
        finally
        {
            try
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, recursive: true);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A smoke test that cannot tidy up after itself should not fail for it.
            }
        }
    }

    /// <summary>
    /// The item transfer package: a file goes whole and in parts, either way, and the host deletes it.
    /// </summary>
    /// <remarks>
    /// Two claims only a restore from the real <c>.nupkg</c> can check. One is the dependency: stream 21 is
    /// E5 and no part of E30, so it has to work without the GEM package. The other is an item asked for in
    /// parts, which goes on after the handler that answered has returned.
    /// </remarks>
    private static async Task ItemTransferResolvesAsync()
    {
        const string Program = ItemType.UnformattedProcessProgram;

        var (hostSide, machineSide) = InMemorySecsTransport.CreatePair();

        var machineServices = new ServiceCollection();
        machineServices.AddSingleton<ISecsTransport>(machineSide);
        machineServices.AddSecsGem().AddItemTransferEquipment(new ItemInMemoryStore(ItemType.Writable(Program)));

        var hostServices = new ServiceCollection();
        hostServices.AddSingleton<ISecsTransport>(hostSide);
        hostServices.AddSecsGem().AddItemTransferHost(new ItemInMemoryStore(), static options => options.PartSize = 30_000);

        await using var machineProvider = machineServices.BuildServiceProvider();
        await using var hostProvider = hostServices.BuildServiceProvider();

        var machineRouter = machineProvider.GetRequiredService<ISecsMessageRouter>();
        var hostRouter = hostProvider.GetRequiredService<ISecsMessageRouter>();

        for (byte function = 1; function < 20; function += 2)
        {
            Assert(machineRouter.TryGetHandler(21, function, out _), $"the machine does not answer S21F{function}");
            Assert(hostRouter.TryGetHandler(21, function, out _) == (function != 11), $"the host is wrong about S21F{function}");
        }

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var hostLink = hostProvider.GetRequiredService<HsmsConnection>();
        var machineLink = machineProvider.GetRequiredService<HsmsConnection>();
        var running = Task.WhenAll(hostLink.RunAsync(cts.Token), machineLink.RunAsync(cts.Token));

        while (!hostLink.IsSelected || !machineLink.IsSelected)
        {
            await Task.Delay(5, cts.Token).ConfigureAwait(false);
        }

        var host = hostProvider.GetRequiredService<ItemTransferPeer>();
        var small = new Item { Type = Program, Id = "SMALL", Content = ItemContent.FromText("STEP 1") };
        var large = new Item { Type = Program, Id = "LARGE", Content = ItemContent.From(new byte[100_000]) };

        Assert((await host.SendAsync(small, cts.Token).ConfigureAwait(false)).IsAccepted, "an item sent whole was refused");
        Assert((await host.SendInPartsAsync(large, cts.Token).ConfigureAwait(false)).IsAccepted, "an item sent in parts was refused");

        var whole = await host.RequestAsync(Program, "SMALL", cts.Token).ConfigureAwait(false);
        var parts = await host.RequestInPartsAsync(Program, "LARGE", cts.Token).ConfigureAwait(false);

        Assert(whole.Item?.Content.GetText() == "STEP 1", $"the item came back whole as {whole}");
        Assert(parts.Item?.Content.Length == 100_000, $"the item came back in parts as {parts}");
        Assert((await host.DeleteAllAsync(Program, cts.Token).ConfigureAwait(false)).IsAccepted, "the delete was refused");
        Assert((await host.ListAsync(Program, cts.Token).ConfigureAwait(false)).Items.Count == 0, "something outlived the delete");

        await cts.CancelAsync().ConfigureAwait(false);

        try
        {
            await running.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // That is how the loops stop.
        }
    }

    /// <summary>
    /// The subsystem package: one end asks stream 18's eight questions and the other answers them.
    /// </summary>
    /// <remarks>
    /// Two claims only a restore from the real <c>.nupkg</c> can check. One is the dependency: a carrier
    /// ID reader does not implement GEM, so the package has to work without it. The other is a question
    /// and its answer over a link, with a byte in it that is not ASCII.
    /// </remarks>
    private static async Task SubsystemsResolveAsync()
    {
        var reader = new SubsystemInMemoryService().AddTarget("01");

        reader.SetId("01", "FOUP-0042");
        reader.SetData("01", "RAW", new byte[] { 0x00, 0x7F, 0x80, 0xFF });

        var (hostSide, readerSide) = InMemorySecsTransport.CreatePair();

        var readerServices = new ServiceCollection();
        readerServices.AddSingleton<ISecsTransport>(readerSide);
        readerServices.AddSecsGem().AddSubsystemEquipment(reader);

        var hostServices = new ServiceCollection();
        hostServices.AddSingleton<ISecsTransport>(hostSide);
        hostServices.AddSecsGem().AddSubsystemHost();

        await using var readerProvider = readerServices.BuildServiceProvider();
        await using var hostProvider = hostServices.BuildServiceProvider();

        var readerRouter = readerProvider.GetRequiredService<ISecsMessageRouter>();
        var hostRouter = hostProvider.GetRequiredService<ISecsMessageRouter>();

        Assert(
            SubsystemEquipment.HandledMessages.Count == 8,
            $"the subsystem declares {SubsystemEquipment.HandledMessages.Count} message(s), not eight");

        foreach (var (stream, function) in SubsystemEquipment.HandledMessages)
        {
            Assert(readerRouter.TryGetHandler(stream, function, out _), $"nothing answers S{stream}F{function}");
            Assert(!hostRouter.TryGetHandler(stream, function, out _), $"the host claimed S{stream}F{function}, which it sends");
        }

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var hostLink = hostProvider.GetRequiredService<HsmsConnection>();
        var readerLink = readerProvider.GetRequiredService<HsmsConnection>();
        var running = Task.WhenAll(hostLink.RunAsync(cts.Token), readerLink.RunAsync(cts.Token));

        while (!hostLink.IsSelected || !readerLink.IsSelected)
        {
            await Task.Delay(5, cts.Token).ConfigureAwait(false);
        }

        var host = hostProvider.GetRequiredService<SubsystemHost>();
        var carrier = await host.ReadIdAsync("01", cts.Token).ConfigureAwait(false);

        Assert(carrier.Id == "FOUP-0042" && carrier.Status.Head == "IDLE", $"the tag came back as {carrier.Result} '{carrier.Id}' ({carrier.Status})");

        var raw = await host.ReadDataAsync(new SubsystemDataRequest { TargetId = "01", Segment = "RAW" }, cts.Token).ConfigureAwait(false);

        Assert(raw.Data.Span.SequenceEqual(new byte[] { 0x00, 0x7F, 0x80, 0xFF }), $"the data came back as {Convert.ToHexString(raw.Data.Span)}");

        var nobody = await host.ReadIdAsync("09", cts.Token).ConfigureAwait(false);

        Assert(nobody.Result == SubsystemResult.CommunicationError, $"a head there is none of answered {nobody.Result}");

        await cts.CancelAsync().ConfigureAwait(false);

        try
        {
            await running.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // That is how the loops stop.
        }
    }

    /// <summary>
    /// The material package, whose two ends declare different messages.
    /// </summary>
    /// <remarks>
    /// Two containers, as a fab has two processes. The four registrations of a machine go on one
    /// routing table, where a primary declared twice would fail as it is resolved.
    /// </remarks>
    private static async Task MaterialResolvesAsync()
    {
        var equipmentServices = new ServiceCollection();

        equipmentServices
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddMaterialEquipment()
            .AddMaterialHandoff()
            .AddMaterialTransferJobs()
            .AddMaterialTransferPartner();

        await using var equipmentProvider = equipmentServices.BuildServiceProvider();

        _ = equipmentProvider.GetRequiredService<MaterialEquipment>();
        _ = equipmentProvider.GetRequiredService<MaterialHandoff>();
        _ = equipmentProvider.GetRequiredService<MaterialTransferPartner>();

        var equipmentRouter = equipmentProvider.GetRequiredService<ISecsMessageRouter>();

        foreach (var (stream, function) in MaterialEquipment.HandledMessages
            .Concat(MaterialHandoff.HandledMessages)
            .Concat(MaterialTransferJobs.EquipmentMessages)
            .Concat(MaterialTransferPartner.HandledMessages))
        {
            Assert(equipmentRouter.TryGetHandler(stream, function, out _), $"S{stream}F{function} has no handler at the machine");
        }

        Assert(
            !equipmentRouter.TryGetHandler(3, 5, out _) && !equipmentRouter.TryGetHandler(4, 23, out _),
            "the machine answers a message it is the one that sends");

        var hostServices = new ServiceCollection();

        hostServices
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddMaterialHost()
            .AddMaterialTransferJobHost();

        await using var hostProvider = hostServices.BuildServiceProvider();

        _ = hostProvider.GetRequiredService<MaterialHost>();

        var hostRouter = hostProvider.GetRequiredService<ISecsMessageRouter>();

        Assert(
            hostRouter.TryGetHandler(3, 5, out _) && hostRouter.TryGetHandler(3, 11, out _) && hostRouter.TryGetHandler(4, 23, out _),
            "the router is missing one of the machine's primaries");

        Assert(!hostRouter.TryGetHandler(3, 1, out _), "the host answers S3F1, which it is the one that sends");

        // The error pair is the objects package's, so an answer that carries one proves the dependency.
        var refused = equipmentProvider.GetRequiredService<MaterialTransferJobs>().AnswerCommand(1, MaterialTransferCommands.Stop, []);

        Assert(
            !refused.IsAccepted && refused.Errors[0].Code == ServiceErrorCodes.UnsupportedOption,
            "a machine without transfer jobs did not refuse a command");

        // And the inventory: a host names what is at a port, and only at one there is.
        var inventory = (MaterialInMemorySource)equipmentProvider.GetRequiredService<IMaterialSource>();

        inventory.AddPort(portId: 1, location: 4);

        Assert(inventory.Load(location: 4, materialId: string.Empty, quantity: 25), "the inventory refused material it had room for");

        Assert(
            await inventory.AcceptMaterialIdAsync(1, "LOT-SMOKE", CancellationToken.None).ConfigureAwait(false) == MaterialIdAcknowledgement.Accepted
                && inventory.Find(4)!.MaterialId == "LOT-SMOKE",
            "the inventory did not take the name of what is at a port");

        Assert(
            await inventory.AcceptMaterialIdAsync(2, "LOT-SMOKE", CancellationToken.None).ConfigureAwait(false) == MaterialIdAcknowledgement.InvalidPort,
            "the inventory took a name for a port nobody declared");
    }

    /// <summary>
    /// The object services package, where the registration encodes a decision.
    /// </summary>
    /// <remarks>
    /// Stream 14 is symmetric, so what separates the two registrations is whether this end has
    /// objects to answer about - and that shows up in the routing table rather than in the API.
    /// Worth checking from a packaged assembly, because it is the one thing about this package a
    /// consumer gets wrong by guessing.
    /// </remarks>
    private static async Task ObjectServicesResolveAsync()
    {
        var askOnly = new ServiceCollection();

        askOnly
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddObjectServices();

        await using var askProvider = askOnly.BuildServiceProvider();

        var asker = askProvider.GetRequiredService<ObjectServices>();
        var askRouter = askProvider.GetRequiredService<ISecsMessageRouter>();

        Assert(!asker.CanAnswer, "an end with no object provider says it can answer");
        Assert(
            !askRouter.TryGetHandler(14, 1, out _),
            "an end with no objects declared S14F1, so it will refuse GetAttr instead of answering S9F5");
        Assert(
            askRouter.TryGetHandler(14, 21, out _),
            "an end that can ask for a service will not hear how it ended");

        var withObjects = new ServiceCollection();

        withObjects
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddObjectProvider();

        await using var objectProvider = withObjects.BuildServiceProvider();

        Assert(objectProvider.GetRequiredService<ObjectServices>().CanAnswer, "an end with a provider says it cannot answer");

        var router = objectProvider.GetRequiredService<ISecsMessageRouter>();

        // Every primary of stream 14 but the one that says a service has ended, and S1F19, stream 1's one
        // row of E39.
        Assert(ObjectServices.HandledMessages.Count == 14, $"the stream declares {ObjectServices.HandledMessages.Count} primaries, not fourteen");
        Assert(ObjectServices.HandledCompletions is [(14, 21)], "the packed object services do not declare S14F21");

        for (var function = 1; function < 28; function += 2)
        {
            Assert(router.TryGetHandler(14, (byte)function, out _), $"S14F{function} has no handler");
        }

        Assert(
            ObjectServices.HandledMessages.Contains(((byte)1, (byte)19)),
            "the packed object services lost S1F19, so stream 1's E39 row did not come out of the package");

        Assert(
            !askRouter.TryGetHandler(1, 19, out _),
            "an end with no objects declared S1F19, so it will answer an attribute get instead of S9F5");

        foreach (var (stream, function) in ObjectServices.HandledMessages)
        {
            Assert(
                router.TryGetHandler(stream, function, out _),
                $"the router has no handler for S{stream}F{function}, so AddObjectProvider did not declare it");
        }

        // And an attribute value out of the packaged assembly: ATTRDATA has no format of its own,
        // so the thing worth checking is that a structure survives being stored and read back.
        var objects = (ObjectInMemoryProvider)objectProvider.GetRequiredService<IObjectProvider>();

        var carrier = new ObjectName("Carrier", "CAR-SMOKE");
        objects.Add(carrier);

        using (var slotMap = SecsItem.L(SecsItem.A("1"), SecsItem.U1(1, 2, 3)))
        {
            Assert(objects.Set(carrier, "SlotMap", slotMap), "the provider refused an attribute on an object it holds");
        }

        var values = await objects.ReadAsync(carrier, ["SlotMap"], CancellationToken.None).ConfigureAwait(false);

        Assert(values is { Count: 1 }, $"the provider returned {values?.Count} attribute(s), not one");

        var attribute = values![0];

        Assert(attribute.Name == "SlotMap", $"the attribute came back as {attribute.Name}");
        Assert(attribute.Value.IsList && attribute.Value.Count == 2, "the structure did not survive the store");
        Assert(attribute.Value.Items[1].Count == 3, "the inner list lost its values");

        attribute.Value.Dispose();
    }

    /// <summary>
    /// The carrier package, which is the one that enforces rather than carries.
    /// </summary>
    /// <remarks>
    /// Two things only a packaged assembly can check. One: registering the equipment declares both
    /// halves of E87 - the six carrier primaries and those of object services - because a
    /// machine that declared only the first six would answer every action and never give up a
    /// slot map. Two: the state machines actually refuse, which is the whole of what this package
    /// is for and would be a silent no-op if the build had dropped something.
    /// </remarks>
    private static async Task CarriersResolveAsync()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddCarrierEquipment(manager =>
            {
                manager.AddPort(1);
                manager.AddStorageLocation("BUFFER-1");
            })
            .AddGemEquipment(
                (model, from) => model.AddStatusVariable(
                    5_109u,
                    "CarrierLocationMatrix",
                    new CarrierVariables(from.GetRequiredService<CarrierManager>()).CarrierLocationMatrix),
                runAsHostedService: false);

        await using var provider = services.BuildServiceProvider();

        var router = provider.GetRequiredService<ISecsMessageRouter>();

        Assert(
            provider.GetRequiredService<GemEquipmentModel>().Variables[5_109u].Read() is { Count: 2 } matrix
                && matrix[1][0].GetString() == "BUFFER-1",
            "the machine's model did not read where its carriers are");

        // Declared out of the packed assembly, which is the only place a declaration list that did not
        // travel shows up as a message nobody answers.
        foreach (var function in (byte[])[17, 19, 25, 27, 29, 31])
        {
            Assert(router.TryGetHandler(3, function, out _), $"S3F{function} has no handler");
        }

        Assert(
            CarrierEquipment.HandledMessages.Count == 6,
            $"the packed equipment declares {CarrierEquipment.HandledMessages.Count} primaries, not six");

        Assert(
            router.TryGetHandler(14, 1, out _) && router.TryGetHandler(14, 17, out _),
            "the router is missing object services, so a host could never read a slot map");

        Assert(
            provider.GetRequiredService<IObjectProvider>() is CarrierObjectProvider,
            "stream 14 is not answered out of the carriers");

        // The third object type, out of the packed assembly: only a machine with a buffer has it.
        var carrierObjects = (CarrierObjectProvider)provider.GetRequiredService<IObjectProvider>();
        var types = await carrierObjects.GetObjectTypesAsync(CancellationToken.None).ConfigureAwait(false);

        Assert(
            types.Contains(CarrierObjectProvider.StorageLocationType),
            $"the object types are [{string.Join(", ", types)}], with no storage location among them");

        var places = await carrierObjects.GetInstancesAsync(CarrierObjectProvider.StorageLocationType, CancellationToken.None).ConfigureAwait(false);

        Assert(places is ["BUFFER-1"], $"the storage locations are [{string.Join(", ", places)}]");

        // And the rules, through the packaged assembly: a carrier nobody has verified cannot be
        // accessed, and the refusal says which state refused it.
        var manager = provider.GetRequiredService<CarrierManager>();
        List<string> numbers = [];

        manager.CarrierStateChanged += (_, args) => numbers.Add($"{(int)args.Transition}{args.Reason}");
        manager.PortStateChanged += (_, args) => numbers.Add($"port {string.Join('+', args.Transitions)}");

        Assert(manager.SetServiceStatus(1, inService: true).IsAccepted, "the port refused to go in service");
        Assert(manager.SetTransferState(1, PortTransferState.ReadyToLoad).IsAccepted, "the port refused to be ready to load");
        Assert(
            manager.Perform(new CarrierActionRequest
            {
                Action = CarrierActions.Bind,
                CarrierId = "CAR-SMOKE",
                PortId = 1,
                Properties = new CarrierProperties { Capacity = 3, SlotMap = [CarrierSlotState.NotEmpty, CarrierSlotState.NotEmpty, CarrierSlotState.Empty] },
            }).IsAccepted,
            "the carrier could not be bound to its port");
        Assert(manager.BeginTransfer(1).IsAccepted, "no transfer could begin at a port that is ready for one");
        Assert(manager.FailTransfer(1).IsAccepted, "a transfer that had begun could not fail");
        Assert(manager.PlaceCarrier(1).IsAccepted, "the port refused the carrier it was held for");

        var tooEarly = manager.BeginAccess("CAR-SMOKE");

        Assert(!tooEarly.IsAccepted, "an unverified carrier was accessed");
        Assert(
            tooEarly.Acknowledgement == CarrierAcknowledgement.CannotPerformNow,
            $"the refusal came back as {tooEarly.Acknowledgement}");

        Assert(
            tooEarly.Errors is [{ Code: ServiceErrorCodes.CommandNotValidForState }]
                && tooEarly.Errors[0].Text.Contains("not verified", StringComparison.Ordinal),
            $"the refusal said '{tooEarly}'");

        Assert(manager.ReadCarrierId(1, "CAR-SMOKE").IsAccepted, "the identifier was refused");
        Assert(
            manager.ReadSlotMap("CAR-SMOKE", [CarrierSlotState.CorrectlyOccupied, CarrierSlotState.CorrectlyOccupied, CarrierSlotState.Empty]).IsAccepted,
            "the slot map was refused");
        Assert(manager.BeginAccess("CAR-SMOKE").IsAccepted, "a verified carrier was not accessed");

        var carrier = manager.FindCarrier("CAR-SMOKE");

        Assert(carrier is not null, "the carrier went missing");
        Assert(carrier!.AccessStatus == CarrierAccessStatus.InAccess, $"the carrier is {carrier.AccessStatus}");
        Assert(carrier.SubstrateCount == 2, $"the slot map counted {carrier.SubstrateCount} substrates, not two");
        Assert(
            numbers is ["port 2+4", "port 8", "2", "12", "17", "port 2", "port 2", "port 6", "port 10+5", "port 3", "port 6", "6", "13", "18"],
            $"the transitions were [{string.Join(", ", numbers)}]");

        // A second box with the first one's label, at a port that has no reader: the name was typed.
        manager.AddPort(3);
        List<string> told = [];

        manager.DuplicateCarrierId += (_, args) => told.Add($"{args.Carrier?.CarrierId} at {args.Port.PortId}");
        manager.UnknownCarrierId += (_, args) => told.Add($"nobody at {args.Port.PortId}");
        Assert(
            manager.SetServiceStatus(3, inService: true).IsAccepted
                && manager.SetTransferState(3, PortTransferState.ReadyToLoad).IsAccepted
                && manager.SetIdReaderAvailable(3, isAvailable: false).IsAccepted
                && manager.PlaceCarrier(3).IsAccepted
                && manager.ReadCarrierId(3, null).IsAccepted,
            "a carrier could not be put down where there is no reader");
        Assert(!manager.ReadCarrierId(3, "CAR-SMOKE").IsAccepted, "two carriers have one name");
        Assert(told is ["nobody at 3", "CAR-SMOKE at 3"], $"the host would be told [{string.Join(", ", told)}]");

        // And the buffer: a carrier is in one place, and one that is wanted out is promised and waits.
        Assert(
            manager.Perform(new CarrierActionRequest { Action = CarrierActions.CarrierNotification, CarrierId = "CAR-STORED" }).IsAccepted,
            "the machine could not be told of a carrier");
        Assert(manager.StoreCarrier("BUFFER-1", "CAR-STORED").IsAccepted, "the buffer refused a carrier it had room for");
        Assert(
            manager.FindCarrier("CAR-STORED") is { LocationId: "BUFFER-1", PortId: null },
            "the carrier does not know where it is");
        Assert(!manager.StoreCarrier("BUFFER-1", "CAR-SMOKE").IsAccepted, "two carriers were put in one place");
        Assert(
            manager.Perform(new CarrierActionRequest { Action = CarrierActions.CarrierOut, CarrierId = "CAR-STORED" }).Acknowledgement
                == CarrierAcknowledgement.WillBePerformed,
            "a carrier in the buffer could not be asked for");
        Assert(manager.CarrierOutQueue.Count == 1, "the carrier that was asked for is not waiting");
    }

    /// <summary>
    /// E87 and E90 in one machine, which is the thing no single package can check.
    /// </summary>
    /// <remarks>
    /// Stream 14 has one provider per connection, and two packages each contribute one. Until they
    /// composed, the second registration quietly did nothing - a machine would answer carrier
    /// attributes and no substrate attributes at all, with nothing anywhere saying so. Worth a
    /// check from a packaged assembly, because it is the one fault in this stack that a passing
    /// build and a passing test run would both have missed.
    /// </remarks>
    private static async Task CarriersAndSubstratesComposeAsync()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddCarrierEquipment(manager => manager.AddPort(1))
            .AddSubstrateTracking(tracker =>
            {
                tracker.AddLocation("SLOT-1");
                tracker.AddLocation("CHUCK");
            });

        await using var provider = services.BuildServiceProvider();

        var tracker = provider.GetRequiredService<SubstrateTracker>();
        List<string> numbers = [];

        tracker.SubstrateStateChanged += (_, args) => numbers.Add($"{(int)args.Transition}");
        tracker.LocationChanged += (_, args) => numbers.Add($"{args.Location.LocationId} {args.Transition}");

        Assert(tracker.Add("W01", "SLOT-1", slotId: 3).IsAccepted, "the tracker refused a substrate at an empty location");
        Assert(tracker.MoveTo("W01", "CHUCK").IsAccepted, "the substrate could not be moved to work");
        Assert(tracker.BeginProcessing("W01").IsAccepted, "work could not start on a substrate at work");

        var tooLate = tracker.MoveTo("W01", "SLOT-1");

        Assert(!tooLate.IsAccepted, "a substrate in process was moved");
        Assert(tooLate.Reason.Contains("InProcess", StringComparison.Ordinal), $"the refusal said '{tooLate.Reason}'");

        // The composition: one provider behind the connection, answering for both standards.
        var objects = provider.GetRequiredService<ObjectServices>().Provider;

        Assert(objects is not null, "the machine has no object provider at all");
        Assert(objects is CompositeObjectProvider, $"the provider is a {objects!.GetType().Name}, so one package lost");

        var types = await objects.GetObjectTypesAsync(CancellationToken.None).ConfigureAwait(false);

        foreach (var expected in new[] { "Carrier", "LoadPort", "Substrate", "SubstLoc" })
        {
            Assert(types.Contains(expected, StringComparer.Ordinal), $"stream 14 does not answer for {expected}");
        }

        var read = await objects.ReadAsync(
            new ObjectName(SubstrateObjectProvider.SubstrateType, "W01"),
            ["SubstProcState", "SubstType"],
            CancellationToken.None).ConfigureAwait(false);

        Assert(read is not null, "the substrate did not come back");
        Assert(read!.Count == 2, $"the substrate answered {read.Count} attribute(s), not two");

        foreach (var attribute in read)
        {
            if (attribute.Name == "SubstType")
            {
                Assert(attribute.Value.Count == 0, "a substrate nobody described came back as some kind of one");
            }
            else
            {
                Assert(
                    attribute.Value.FirstValueOrDefault<byte>() == (byte)SubstrateProcessingState.InProcess,
                    $"the processing state came back as {attribute.Value.FirstValueOrDefault<byte>()}");
            }

            attribute.Value.Dispose();
        }

        // One step done and another to come, and then somebody takes the wafer off the chuck.
        Assert(
            tracker.EndProcessing("W01", SubstrateProcessingState.NeedsProcessing).IsAccepted,
            "a step of the work could not end");
        Assert(!tracker.Remove("W01").IsAccepted, "a wafer on the chuck was forgotten as though it had left");

        var history = tracker.FindSubstrate("W01")!.History;

        Assert(
            history.Count == 2 && history[0].TimeOut == history[1].TimeIn && history[1] is { LocationId: "CHUCK", TimeOut: null },
            $"the wafer's history was {string.Join(", ", history)}");
        Assert(tracker.AcknowledgeRemoval("W01").IsAccepted, "nobody could say that the wafer is gone");

        // Two wafers in a boat are one batch: it fills up once and empties once, and no position speaks.
        var boat = tracker.AddBatchLocation("BOAT", 2);
        var whole = numbers.Count;

        tracker.BatchLocationChanged += (_, args) => numbers.Add($"{args.BatchLocation.BatchLocationId} {args.Transition}");
        Assert(tracker.Add("B01", "BOAT.1").IsAccepted && tracker.Add("B02", "BOAT.2").IsAccepted, "the boat took no two wafers");
        Assert(boat is { State: SubstrateLocationState.Occupied, Positions.Count: 2 }, "a boat with two wafers in it is empty");
        Assert(
            (await objects.GetObjectTypesAsync(CancellationToken.None).ConfigureAwait(false)).Contains(SubstrateObjectProvider.BatchLocationType)
                && tracker.Capture().BatchLocations is [{ BatchLocationId: "BOAT", Positions: 2 }],
            "nobody can ask about the boat");
        Assert(tracker.AcknowledgeRemoval("B01").IsAccepted && tracker.AcknowledgeRemoval("B02").IsAccepted, "the boat could not be emptied");
        Assert(
            numbers.Skip(whole).Where(static one => one.StartsWith("BOAT", StringComparison.Ordinal)).SequenceEqual(["BOAT 1", "BOAT 2"]),
            "the boat did not fill up once and empty once");
        numbers.RemoveRange(whole, numbers.Count - whole);

        Assert(tracker.SetEventsDisabled("CHUCK", true).IsAccepted, "the chuck could not be silenced");

        // A host that registers one, which this machine does not allow until it says so.
        var monitor = new ObjectCreateRequest
        {
            ObjectType = SubstrateObjectProvider.SubstrateType,
            ObjectId = "W02",
            Attributes = [new ObjectAttribute { Name = "SubstLocID", Value = SecsItem.A("CHUCK") }],
        };
        var before = numbers.Count;

        Assert((await objects.CreateAsync(monitor, CancellationToken.None).ConfigureAwait(false)).Errors.Count == 1, "a host registered a wafer nobody let it");
        tracker.AllowsHostRegistration = true;
        tracker.HasIdReader = true;
        Assert((await objects.CreateAsync(monitor, CancellationToken.None).ConfigureAwait(false)).Errors.Count == 0, "a host could not register a wafer");
        Assert(tracker.FindSubstrate("W02") is { LocationId: "CHUCK" }, "the wafer a host registered is not where it said");
        Assert(
            tracker.ReportId("W02", "W03").IsAccepted
                && tracker.FindSubstrate("W02")!.IdState is SubstrateIdState.WaitingForHost
                && !tracker.BeginProcessing("W02").IsAccepted
                && tracker.Cancel("W02").IsAccepted,
            "a wafer that was another did not wait for its host");
        Assert(
            (await objects.DeleteAsync(new ObjectName(SubstrateObjectProvider.SubstrateType, "W02"), [], CancellationToken.None).ConfigureAwait(false)).Count == 0
                && tracker.Substrates.Count == 0,
            "a host could not say that a wafer is gone");

        // And one that a host tells of, with a service that goes by its name.
        var told = SubstrateObjectProvider.UpdateRequest(
            "W04",
            [
                new ObjectAttribute { Name = "SubstType", Value = SecsItem.U1(0) },
                new ObjectAttribute { Name = "SubstProcState", Value = SecsItem.U1(0) },
                new ObjectAttribute { Name = "SubstLocID", Value = SecsItem.A("CHUCK") },
                new ObjectAttribute { Name = "MaterialStatus", Value = SecsItem.U1(3) },
            ]);
        var telling = new ObjectServiceRequest
        {
            Service = told.Service,
            Target = new ObjectName(SubstrateObjectProvider.SubstrateType, "W04"),
            Parameters = told.Parameters,
        };

        Assert(
            (await objects.RequestServiceAsync(telling, CancellationToken.None).ConfigureAwait(false)).Acknowledgement
                is ObjectServiceAcknowledgement.NoSuchObject or ObjectServiceAcknowledgement.UnknownService,
            "a host told of a wafer and nobody let it");
        tracker.AllowsHostUpdates = true;
        Assert(
            (await objects.RequestServiceAsync(telling, CancellationToken.None).ConfigureAwait(false)).Acknowledgement is ObjectServiceAcknowledgement.Completed
                && tracker.FindSubstrate("W04") is { LocationId: "CHUCK", MaterialStatus: 3 }
                && tracker.AcknowledgeRemoval("W04").IsAccepted,
            "a wafer a host told of is not where it said");
        Assert(!numbers.Skip(before).Any(static one => one.StartsWith("CHUCK", StringComparison.Ordinal)), "a silent chuck spoke");
        numbers.RemoveRange(before, numbers.Count - before);

        string[] expectedNumbers = ["1", "10", "SLOT-1 1", "SLOT-1 2", "2", "CHUCK 1", "11", "13", "CHUCK 2", "9"];

        Assert(numbers.SequenceEqual(expectedNumbers), $"the wafer's transitions were {string.Join(", ", numbers)}");
    }

    private static async Task ControlJobsResolveAsync()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddCarrierEquipment(manager => manager.AddPort(1))
            .AddSubstrateTracking(tracker => tracker.AddLocation("SLOT-1"))
            .AddControlJobs();

        await using var provider = services.BuildServiceProvider();

        var manager = provider.GetRequiredService<ControlJobManager>();

        List<ControlJobTransition> transitions = [];
        List<string> moved = [];

        manager.QueueSpace = 2;
        manager.JobStateChanged += (_, change) => transitions.Add(change.Transition);
        manager.MovedToHead += (_, args) => moved.Add(args.Job.ControlJobId);

        Assert(manager.Create("CJ-1", ["CAR-001"]).IsAccepted, "the manager refused a new control job");
        Assert(manager.Create("CJ-0").IsAccepted && manager.AvailableQueueSpace == 0, "the queue does not hold two");
        Assert(manager.Create("CJ-9").Error?.Code == ServiceErrorCodes.Busy, "a full queue took a third");
        Assert(!manager.Select("CJ-0").IsAccepted, "a job that is not at the head of the queue was selected");
        Assert(manager.Command("CJ-0", ControlJobCommand.Cancel).IsAccepted, "a queued job could not be called off");
        Assert(
            transitions is [ControlJobTransition.Created, ControlJobTransition.Created, ControlJobTransition.QueuedToRemoved],
            $"two jobs that came and one that went were announced as {string.Join(", ", transitions)}");

        var tooEarly = manager.Start("CJ-1");

        Assert(!tooEarly.IsAccepted, "a queued control job was started");
        Assert(tooEarly.Reason.Contains("Queued", StringComparison.Ordinal), $"the refusal said '{tooEarly.Reason}'");

        Assert(tooEarly.Error?.Code == ServiceErrorCodes.CommandNotValidForState, $"the refusal's code was {tooEarly.Error?.Code}");
        Assert(
            provider.GetRequiredService<ISecsMessageRouter>().TryGetHandler(16, 27, out _),
            "S16F27 has no handler");
        Assert(manager.Command("CJ-1", ControlJobCommand.HeadOfQueue).IsAccepted, "a queued job would not go to the head");
        Assert(moved is ["CJ-1"], "nobody was told that the queue was reordered");
        Assert(new ControlJobVariables(manager).QueuedCJobs() is { Count: > 0 } queued && queued[0].GetString() == "CJ-1", "QueuedCJobs did not begin with the next job");

        var said = string.Empty;

        manager.JobChanged += (_, args) => said = args.Properties.DataCollectionPlan;
        Assert(manager.Describe("CJ-1", new ControlJobProperties { DataCollectionPlan = "PLAN" }).IsAccepted, "a queued job could not be changed");
        Assert(said == "PLAN", "nobody was told that the job was changed");

        // Three packages, one stream, five object types. A packaging mistake that left one of them
        // out of the composite would show up here and nowhere in the test suite.
        var objects = provider.GetRequiredService<ObjectServices>().Provider;

        Assert(objects is CompositeObjectProvider composite && composite.Providers.Count == 3,
            "stream 14 is not answered by all three packages");

        var types = await objects!.GetObjectTypesAsync(CancellationToken.None).ConfigureAwait(false);

        foreach (var expected in new[] { "Carrier", "LoadPort", "Substrate", "SubstLoc", "ControlJob" })
        {
            Assert(types.Contains(expected, StringComparer.Ordinal), $"stream 14 does not answer for {expected}");
        }

        Assert(manager.SelectNext().IsAccepted && manager.Current?.ControlJobId == "CJ-1", "a queued job could not be selected");
        Assert(manager.ConcurrentJobs == 1 && manager.CurrentJobs is [{ ControlJobId: "CJ-1", IsMaterialReady: false }], "one job selected is not one job");

        // And a create has to find the one provider of three that makes the object.
        var created = await objects.CreateAsync(
            new ObjectCreateRequest
            {
                ObjectType = ControlJobObjectProvider.ControlJobType,
                ObjectId = "CJ-2",
                Attributes =
                [
                    new ObjectAttribute
                    {
                        Name = "ProcessingCtrlSpec",
                        Value = SecsItem.L(SecsItem.L(SecsItem.A("PJ-1"), SecsItem.L(), SecsItem.L())),
                    },
                ],
            },
            CancellationToken.None).ConfigureAwait(false);

        Assert(created.Errors.Count == 0, "the create was refused");
        Assert(created.ObjectId == "CJ-2", $"the machine named the job '{created.ObjectId}'");
        Assert(
            manager.Find("CJ-2")?.Processing is [{ ProcessJobId: "PJ-1" }],
            "the created job does not have the process job it was created for");
    }

    private static async Task ProcessJobsResolveAsync()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddCarrierEquipment(manager => manager.AddPort(1))
            .AddSubstrateTracking(tracker => tracker.AddLocation("SLOT-1"))
            .AddControlJobs()
            .AddProcessJobEquipment(manager => manager.JobSpace = 4);

        await using var provider = services.BuildServiceProvider();

        var manager = provider.GetRequiredService<ProcessJobManager>();
        var router = provider.GetRequiredService<ISecsMessageRouter>();

        // Stream 16 is E40's own, and a ProjectReference build cannot tell whether the handler
        // registration survived packing.
        Assert(router.TryGetHandler(16, 11, out _), "S16F11 has no handler");
        Assert(router.TryGetHandler(16, 29, out _), "S16F29 has no handler");
        Assert(router.TryGetHandler(16, 27, out _), "S16F27, which is the control jobs', has no handler");
        Assert(ProcessJobEquipment.HandledMessages.Count == 11, $"E40 answers {ProcessJobEquipment.HandledMessages.Count} primaries, not eleven");

        using var pressure = SecsItem.F4(1013.5f);

        var created = manager.Create(new ProcessJobDefinition
        {
            ProcessJobId = "PJ-1",
            RecipeId = "RECIPE-7",
            Material = ProcessJobMaterial.InCarriers(new ProcessJobCarrier("CAR-001", [1, 2])),
            RecipeMethod = ProcessJobRecipeMethod.WithVariableTuning,
            Parameters = [new ProcessJobParameter("PRESSURE", pressure)],
        });

        Assert(created.IsAccepted, $"the manager refused a new process job: {created.Reason}");
        Assert(manager.RemainingSpace == 3, $"there is room for {manager.RemainingSpace} more, not three");

        var tooEarly = manager.Start("PJ-1");

        Assert(!tooEarly.IsAccepted, "a queued process job was started");
        Assert(tooEarly.Reason.Contains("Queued", StringComparison.Ordinal), $"the refusal said '{tooEarly.Reason}'");

        List<ProcessJobTransition> transitions = [];
        List<ProcessJobMilestone?> milestones = [];

        manager.JobStateChanged += (_, change) =>
        {
            transitions.Add(change.Transition);
            milestones.Add(change.Milestone);
        };

        Assert(manager.Create(new ProcessJobDefinition { ProcessJobId = "PJ-0", RecipeId = "RECIPE" }).IsAccepted, "a second job was refused");
        Assert(manager.Command("PJ-0", ProcessJobCommands.Cancel).IsAccepted, "a queued job could not be cancelled");
        Assert(manager.Find("PJ-0") is null, "a cancelled job is still on the machine");
        Assert(
            transitions is [ProcessJobTransition.Created, ProcessJobTransition.QueuedToRemoved]
                && milestones is [null, ProcessJobMilestone.Complete],
            $"a job that came and went was announced as {string.Join(", ", transitions)}");

        // The transient states, which are E40's own shape: a pause is accepted, not completed. And it is
        // undone where it was made.
        Assert(manager.BeginSetup("PJ-1").IsAccepted, "setup could not begin");
        Assert(manager.Pause("PJ-1").IsAccepted && manager.Resume("PJ-1").IsAccepted, "a job being set up could not be held");
        Assert(manager.Find("PJ-1")?.State == ProcessJobState.SettingUp, "a resumed job did not go back to being set up");
        Assert(manager.SetupComplete("PJ-1").IsAccepted, "setup could not finish");
        Assert(manager.Pause("PJ-1").IsAccepted, "a processing job could not be paused");
        Assert(manager.Find("PJ-1")?.State == ProcessJobState.Pausing, "a pause landed somewhere other than Pausing");
        Assert(manager.PauseComplete("PJ-1").IsAccepted, "the machine could not finish pausing");

        // Four packages, one stream, six object types. A packaging mistake that left one out of
        // the composite would show up here and nowhere in the test suite.
        var objects = provider.GetRequiredService<ObjectServices>().Provider;

        Assert(objects is CompositeObjectProvider composite && composite.Providers.Count == 4,
            "stream 14 is not answered by all four packages");

        var types = await objects!.GetObjectTypesAsync(CancellationToken.None).ConfigureAwait(false);

        foreach (var expected in new[]
        {
            "Carrier",
            "LoadPort",
            "Substrate",
            "SubstLoc",
            "ControlJob",
            ProcessJobObjectProvider.ProcessJobType,
        })
        {
            Assert(types.Contains(expected, StringComparer.Ordinal), $"stream 14 does not answer for {expected}");
        }

        // And the state is a code, under the name the object has for it.
        var values = await objects.ReadAsync(
            new ObjectName(ProcessJobObjectProvider.ProcessJobType, "PJ-1"),
            ["PRJobState"],
            CancellationToken.None).ConfigureAwait(false);

        Assert(values is { Count: 1 }, "the job did not come back");

        var attribute = values![0];

        Assert(attribute.Name == "PRJobState", $"the attribute came back as {attribute.Name}");
        Assert(
            attribute.Value.FirstValueOrDefault<byte>() == (byte)ProcessJobState.Paused,
            $"the state came back as {attribute.Value.FirstValueOrDefault<byte>()}, not {(byte)ProcessJobState.Paused}");

        attribute.Value.Dispose();
    }

    private static async Task MaterialFlowResolvesAsync()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddCarrierEquipment(manager =>
            {
                manager.AddPort(1);
                manager.SetServiceStatus(1, inService: true);
            })
            .AddSubstrateTracking(tracker => tracker.AddLocation("CHUCK"))
            .AddControlJobs()
            .AddCarrierSubstrateBridge(options => options.SubstrateKind = SubstrateKind.Wafer)
            .AddControlJobSubstrateBridge();

        await using var provider = services.BuildServiceProvider();

        var bridge = provider.GetRequiredService<CarrierSubstrateBridge>();
        var carriers = provider.GetRequiredService<CarrierManager>();
        var substrates = provider.GetRequiredService<SubstrateTracker>();

        // Attached as soon as it resolves, which a ProjectReference build cannot tell apart from
        // a registration that packed wrong.
        Assert(bridge.IsAttached, "the bridge resolved detached");
        Assert(bridge.Options.SubstrateKind == SubstrateKind.Wafer, "the registration's options did not reach the bridge");

        Assert(carriers.SetTransferState(1, PortTransferState.ReadyToLoad).IsAccepted, "port 1 would not take a carrier");
        Assert(
            carriers.Perform(new CarrierActionRequest
            {
                Action = CarrierActions.CarrierNotification,
                CarrierId = "CAR-001",
                Properties = new CarrierProperties { Capacity = 5, SlotMap = SmokeSlotMap(1, 1, 0, 1, 1) },
            }).IsAccepted,
            "the carrier could not be announced");
        Assert(carriers.PlaceCarrier(1).IsAccepted, "the carrier could not be placed");
        Assert(carriers.ReadCarrierId(1, "CAR-001").IsAccepted, "the identifier would not verify");

        // Not yet: an unread map is not a bill of materials.
        Assert(substrates.Substrates.Count == 0, "substrates appeared before the slot map was read");

        Assert(
            carriers.ReadSlotMap("CAR-001", SmokeSlotMap(1, 1, 0, 1, 1)).IsAccepted,
            "the slot map would not verify");

        // Four wafers out of five slots, and not a line of application code in between.
        Assert(substrates.Substrates.Count == 4, $"the slot map became {substrates.Substrates.Count} substrates, not four");
        Assert(bridge.SubstratesOf("CAR-001").Count == 4, "the bridge does not remember what it created");

        var wafer = substrates.FindSubstrate("CAR-001-04");

        Assert(wafer is not null, "slot four's wafer is not there under the name the convention gives it");
        Assert(wafer!.LocationId == "CAR-001-SLOT-04", $"it is at {wafer.LocationId}");
        Assert(wafer.DestinationLocationId == "CAR-001-SLOT-04", "it has nowhere to go back to");
        Assert(wafer.Kind == SubstrateKind.Wafer, $"its kind is '{wafer.Kind}'");
        Assert(substrates.FindSubstrate("CAR-001-03") is null, "the empty slot became a wafer");

        // And the host of a control job sends it on: slot for slot, and by how it came out.
        var outputs = provider.GetRequiredService<ControlJobSubstrateBridge>();
        var lots = provider.GetRequiredService<ControlJobManager>();
        var sent = new ControlJobProperties
        {
            Processing = [new ControlJobProcessing("PJ-1")],
            MaterialOutput = [new ControlJobMaterialMove(new ControlJobSlots("CAR-001", [4]), new ControlJobSlots("CAR-002", [9]))],
            MaterialOutputByStatus = [new ControlJobStatusOutput(4, new ControlJobSlots("REJECTS", [1]))],
        };

        Assert(outputs.IsAttached, "the output bridge resolved detached");
        Assert(
            !lots.Create("CJ-1", new ControlJobProperties
            {
                Processing = [new ControlJobProcessing("PJ-1")],
                MaterialOutput = [new ControlJobMaterialMove(null, new ControlJobSlots("CAR-002"))],
            }).IsAccepted,
            "material from nowhere was accepted");
        Assert(
            lots.Create("CJ-1", sent).IsAccepted && lots.Select("CJ-1").IsAccepted && lots.MaterialReady("CJ-1").IsAccepted,
            "the lot would not start");
        Assert(wafer.DestinationLocationId == "CAR-002-SLOT-09", $"it is to go to {wafer.DestinationLocationId}");
        Assert(outputs.Grade("CJ-1", "CAR-001-04", 4).Count == 1, "nobody took the reject");
        Assert(wafer.DestinationLocationId == "REJECTS-SLOT-01", $"the reject is to go to {wafer.DestinationLocationId}");
    }

    private static async Task ProcessJobFlowResolvesAsync()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddSubstrateTracking(tracker =>
            {
                tracker.AddLocation("CHUCK");
                tracker.AddLocation("SLOT-1");
                tracker.AddLocation("SLOT-2");
            })
            .AddProcessJobEquipment()
            .AddProcessJobSubstrateBridge();

        await using var provider = services.BuildServiceProvider();

        var bridge = provider.GetRequiredService<ProcessJobSubstrateBridge>();
        var substrates = provider.GetRequiredService<SubstrateTracker>();
        var jobs = provider.GetRequiredService<ProcessJobManager>();

        Assert(bridge.IsAttached, "the process job bridge resolved detached");

        Assert(substrates.Add("W01", "SLOT-1", slotId: 1).IsAccepted, "W01 could not be tracked");
        Assert(substrates.Add("W02", "SLOT-2", slotId: 2).IsAccepted, "W02 could not be tracked");
        Assert(
            jobs.Create(new ProcessJobDefinition
            {
                ProcessJobId = "PJ-1",
                RecipeId = "RECIPE-7",
                Material = ProcessJobMaterial.Substrates("W01", "W02"),
            }).IsAccepted,
            "the job could not be created");

        Assert(jobs.BeginSetup("PJ-1").IsAccepted, "setup could not begin");
        Assert(jobs.SetupComplete("PJ-1").IsAccepted, "setup could not finish");
        Assert(substrates.MoveTo("W01", "CHUCK").IsAccepted, "W01 could not reach the chuck");
        Assert(substrates.BeginProcessing("W01").IsAccepted, "work could not start on W01");

        Assert(jobs.Command("PJ-1", ProcessJobCommands.Stop).IsAccepted, "the job could not be stopped");
        Assert(jobs.StopComplete("PJ-1").IsAccepted, "the machine could not finish stopping");

        // The whole point of the join: E40's ending reached E90's wafers with nobody calling
        // anything, and the two wafers ended differently because they were in different states.
        Assert(
            substrates.FindSubstrate("W01")?.ProcessingState == SubstrateProcessingState.Stopped,
            $"W01 is {substrates.FindSubstrate("W01")?.ProcessingState}, not Stopped");

        Assert(
            substrates.FindSubstrate("W02")?.ProcessingState == SubstrateProcessingState.Skipped,
            $"W02 is {substrates.FindSubstrate("W02")?.ProcessingState}, not Skipped");
    }

    private static async Task PerformanceTrackingResolvesAsync()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddSubstrateTracking(tracker => tracker.AddLocation("CHUCK"))
            .AddPerformanceTracking(tracker =>
            {
                tracker.AddModule("EQUIPMENT", new PerformanceModuleOptions { ElementType = PerformanceElementType.Equipment });
                tracker.AddModule("PM1");
            });

        await using var provider = services.BuildServiceProvider();

        var tracker = provider.GetRequiredService<PerformanceTracker>();

        Assert(tracker.Modules.Count == 2, $"the tracker has {tracker.Modules.Count} module(s), not two");

        // Two packages answering stream 14 from one feed, which is the thing a ProjectReference
        // build cannot check: a provider missing from the packed assembly resolves to nothing here.
        var providers = provider.GetServices<IObjectProvider>().ToArray();

        Assert(providers.Length == 2, $"{providers.Length} object provider(s) registered, not two");
        Assert(
            providers.OfType<PerformanceObjectProvider>().Any(),
            "the E116 object provider is not among the registered providers");

        Assert(tracker.BeginTask("PM1", "PURGE", PerformanceTaskType.Support).IsAccepted, "the task could not begin");
        Assert(tracker.BeginTask("PM1", "RECIPE-7", PerformanceTaskType.Process).IsAccepted, "the next task could not follow it");
        Assert(
            tracker.FindModule("PM1")?.Transition == PerformanceTransition.BusyToBusy,
            $"the second task came by {tracker.FindModule("PM1")?.Transition}");
        Assert(tracker.Block("PM1", PerformanceBlockedReason.Paused, "by the operator").IsAccepted, "the module could not be blocked");
        Assert(tracker.CombinedState() == PerformanceState.Blocked, $"the machine is {tracker.CombinedState()}, not Blocked");
        Assert(tracker.FindModule("PM1")?.HasTask == true, "the block threw away the task it interrupted");
        Assert(!tracker.Block("PM1", PerformanceBlockedReason.Paused, "by the operator").IsAccepted, "the same block was accepted twice");
        Assert(tracker.Unblock("PM1").IsAccepted, "the module could not be unblocked");
        Assert(
            tracker.FindModule("PM1")?.State == PerformanceState.Busy,
            $"PM1 is {tracker.FindModule("PM1")?.State} after unblocking, not Busy");
        Assert(tracker.EndTask("PM1").IsAccepted, "the task could not end");

        var statistics = tracker.Statistics("PM1");

        Assert(statistics is not null, "a declared module has no statistics");
        Assert(statistics!.TasksCompleted == 2, $"{statistics.TasksCompleted} task(s) completed, not two");
        Assert(statistics.Total == statistics.TimeIdle + statistics.TimeBusy + statistics.TimeBlocked,
            "the three times do not add up to the window");

        // A module's name is the factory's and its state is not: a host that could set an EPT state could
        // record a chamber as productive while it stood empty.
        IObjectProvider module = new PerformanceObjectProvider(tracker);

        var refused = await module.WriteAsync(
            new ObjectName(PerformanceObjectProvider.TrackerType, "PM1"),
            [new ObjectAttribute { Name = "EPTState", Value = SecsItem.U1(1) }],
            CancellationToken.None).ConfigureAwait(false);

        var named = await module.WriteAsync(
            new ObjectName(PerformanceObjectProvider.TrackerType, "PM1"),
            [new ObjectAttribute { Name = "EPTElementName", Value = SecsItem.A("ETCH-A") }],
            CancellationToken.None).ConfigureAwait(false);

        Assert(named is [] && tracker.FindModule("PM1")?.ElementName == "ETCH-A", "a host could not name a module");

        Assert(refused is [{ Code: ServiceErrorCodes.ReadOnlyAttribute }], "a host was allowed to set an EPT state");
    }

    private static async Task EnhancedServicesResolveAsync()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem()
            .UseInMemoryTransport()

            // GEM and both halves of E39 on one machine. Both declare primaries of stream 2, and only
            // a restore from the real .nupkg files can prove they do not tread on each other.
            .AddGemEquipment(
                model => model
                    .AddStandardVariable(1u, GemStandardVariable.ControlState)
                    .AddControlStateEvents(offline: 3_000u, local: 3_001u, remote: 3_002u)
                    .AddSpoolEvents(activated: 3_100u, deactivated: 3_101u, transmitFailure: 3_102u),
                runAsHostedService: false)
            .AddObjectProvider()
            .AddEnhancedServiceProvider<EnhancedInMemoryProvider>();

        await using var provider = services.BuildServiceProvider();

        var router = provider.GetRequiredService<ISecsMessageRouter>();
        var equipment = provider.GetRequiredService<EnhancedServicesEquipment>();

        // Off-line covers the whole link: the gate is on the connection the two packages share, and it
        // has not heard of either of them.
        var gem = provider.GetRequiredService<GemEquipment>();
        var link = provider.GetRequiredService<HsmsConnection>();

        Assert(gem.Model.ControlStateEvents == new GemControlStateEvents(3_000u, 3_001u, 3_002u), "the control state events were lost");
        Assert(gem.Model.SpoolEvents == new GemSpoolEvents(3_100u, 3_101u, 3_102u), "the spool events were lost");
        Assert(gem.Model.Variables[1u].Read().Equals(SecsItem.U1(5)), "ControlState was not read from the equipment");

        // Its own events reach the jobs, with nobody there to report them to.
        var paused = new ControlJobManager { KnowsEvent = gem.Model.Events.ContainsKey };

        gem.EventOccurred += (_, happened) => paused.PauseOnEvent(happened.EventId);
        Assert(
            !paused.Create("CJ-1", new ControlJobProperties { Processing = [new ControlJobProcessing("PJ-1")], PauseEventIds = [9u] }).IsAccepted,
            "a job was to pause at an event there is none of");
        Assert(
            paused.Create("CJ-1", new ControlJobProperties { Processing = [new ControlJobProcessing("PJ-1")], PauseEventIds = [3_100u] }).IsAccepted
                && paused.Select("CJ-1").IsAccepted
                && paused.MaterialReady("CJ-1").IsAccepted,
            "the job that is to pause would not run");
        Assert(!await gem.TriggerEventAsync(3_100u), "a report went out with nobody there");
        Assert(paused.Find("CJ-1")!.State == ControlJobState.Paused, $"the event left the job {paused.Find("CJ-1")!.State}");
        Assert(gem.IsOnline && link.PrimaryGate!.MayArrive(2, 49), "a machine that starts on-line does not take S2F49");
        Assert(gem.GoOffline() && !gem.IsOnline, "the machine did not go off-line");
        Assert(!link.PrimaryGate!.MayArrive(2, 49) && link.PrimaryGate.MayArrive(1, 17), "off-line let S2F49 in, or kept S1F17 out");

        // Nor may it ask for the time, and it says so without a link to ask on.
        Assert(!await gem.SynchronizeClockAsync(), "an off-line machine set its clock by a host");

        // Nobody is there to be asked, so the attempt ends at once, where the host has the next word.
        Assert(!await gem.GoOnlineAsync(), "the machine went on-line with nobody to agree to it");
        Assert(gem.ControlState == new GemOptions().FailedOnlineControlState, $"the attempt ended in {gem.ControlState}");

        Assert(
            EnhancedServicesEquipment.HandledMessages is [(2, 49)],
            $"the enhanced set declares {EnhancedServicesEquipment.HandledMessages.Count} primaries, not S2F49 alone");

        foreach (var (stream, function) in EnhancedServicesEquipment.HandledMessages)
        {
            Assert(router.TryGetHandler(stream, function, out _), $"S{stream}F{function} has no handler");
        }

        foreach (var (stream, function) in GemEquipment.HandledMessages.Concat(ObjectServices.HandledMessages))
        {
            Assert(router.TryGetHandler(stream, function, out _), $"S{stream}F{function} lost its handler");
        }

        Assert(
            equipment.Provider is EnhancedInMemoryProvider,
            $"the equipment resolved with {equipment.Provider.GetType().Name}, not the in-memory provider");

        var store = (EnhancedInMemoryProvider)equipment.Provider;

        store.SetCommand("PM1", "START", _ => EnhancedCommandResult.From(EnhancedCommandAcknowledgement.CompletionLater));

        // The two codes worth checking from a packed assembly: HCACK 4 is a success, and HCACK 6
        // is the code the catalogue kept for a stream that can address an object.
        var started = await store.CommandAsync(
            new EnhancedCommandRequest { ObjectSpecification = "PM1", Command = "START" },
            CancellationToken.None).ConfigureAwait(false);

        var nowhere = await store.CommandAsync(
            new EnhancedCommandRequest { ObjectSpecification = "PM9", Command = "START" },
            CancellationToken.None).ConfigureAwait(false);

        Assert(started.IsAccepted, $"HCACK {started.Acknowledgement} did not read as accepted");
        Assert(
            nowhere.Acknowledgement == EnhancedCommandAcknowledgement.NoSuchObject,
            $"a command to an undeclared object answered {nowhere.Acknowledgement}, not NoSuchObject");

        // The first reserved code of each, which a host folds an unreadable answer onto: HCACK 7
        // and CEPACK 5.
        Assert(
            (byte)EnhancedCommandAcknowledgement.Other == 7,
            $"EnhancedCommandAcknowledgement.Other is {(byte)EnhancedCommandAcknowledgement.Other}, not HCACK 7");
        Assert(
            (byte)EnhancedParameterAcknowledgement.Error == 5,
            $"EnhancedParameterAcknowledgement.Error is {(byte)EnhancedParameterAcknowledgement.Error}, not CEPACK 5");
    }

    private static async Task ProductivityResolvesAsync()
    {
        var services = new ServiceCollection();
        var clock = new SmokeClock(new DateTimeOffset(2026, 3, 1, 6, 0, 0, TimeSpan.Zero));

        // Before AddSecsGem, so the application's clock wins: the whole reason this registration
        // hangs off the SECS builder is that it takes the container's TimeProvider.
        services.AddSingleton<TimeProvider>(clock);

        services
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddProductivityTracking(tracker => tracker.MoveTo(EquipmentState.Standby, "waiting"));

        await using var provider = services.BuildServiceProvider();

        var tracker = provider.GetRequiredService<ProductivityTracker>();
        var router = provider.GetRequiredService<ISecsMessageRouter>();

        Assert(tracker.State == EquipmentState.Standby, $"the tracker resolved {tracker.State}, not Standby");

        // Neither standard defines a message, so nothing may be declared - which only a restore
        // from the packed assemblies can show, because a stray handler would resolve from bin.
        for (byte function = 1; function < 64; function += 2)
        {
            Assert(
                !router.TryGetHandler(2, function, out _),
                $"S2F{function} was declared by a package with no messages");
        }

        clock.Tick(TimeSpan.FromHours(4));
        Assert(tracker.MoveTo(EquipmentState.Productive).IsAccepted, "the tool could not start producing");
        clock.Tick(TimeSpan.FromHours(10));
        tracker.RecordUnits(100, 90, TimeSpan.FromMinutes(5));
        tracker.RecordCycles(100);
        Assert(tracker.MoveTo(EquipmentState.UnscheduledDowntime, "pump failed").IsAccepted, "the tool could not fail");
        clock.Tick(TimeSpan.FromHours(2));
        Assert(tracker.MoveTo(EquipmentState.Standby, "fixed").IsAccepted, "the tool could not be fixed");
        clock.Tick(TimeSpan.FromHours(8));

        var report = tracker.Report();

        Assert(report.Total == TimeSpan.FromHours(24), $"the window is {report.Total}, not a day");
        Assert(
            report.NonScheduled + report.UnscheduledDowntime + report.ScheduledDowntime
            + report.Engineering + report.Standby + report.Productive == report.Total,
            "E10's six buckets do not add up to the window");

        Assert(report.Failures == 1 && report.Repairs == 1, $"{report.Failures} failure(s), {report.Repairs} repair(s)");
        Assert(report.MeanTimeToRepair == TimeSpan.FromHours(2), $"MTTR came out {report.MeanTimeToRepair}");

        // E79's chain telescopes, so the product of the four factors is a free check on each.
        var product = report.AvailabilityEfficiency
            * report.OperationalEfficiency
            * report.RateEfficiency
            * report.QualityEfficiency;

        Assert(
            Math.Abs(product - report.OverallEquipmentEfficiency) < 1e-9,
            $"the four factors multiply to {product} and OEE is {report.OverallEquipmentEfficiency}");

        Assert(
            Math.Abs(report.OverallEquipmentEfficiency - (450d / 1_440d)) < 1e-9,
            $"OEE came out {report.OverallEquipmentEfficiency}, not 450 theoretical minutes in a day");
    }

    private static async Task PerformanceFlowResolvesAsync()
    {
        const string tool = "EQUIPMENT";

        var services = new ServiceCollection();
        var clock = new SmokeClock(new DateTimeOffset(2026, 3, 1, 6, 0, 0, TimeSpan.Zero));

        services.AddSingleton<TimeProvider>(clock);

        services
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddPerformanceTracking(tracker =>
            {
                tracker.AddModule(tool);
                tracker.AddModule("PM1");
            })
            .AddProductivityTracking()
            .AddPerformanceProductivityBridge(
                tool,
                options => options.BlockedStates[PerformanceBlockedReason.Paused] = EquipmentState.Standby);

        await using var provider = services.BuildServiceProvider();

        var bridge = provider.GetRequiredService<PerformanceProductivityBridge>();
        var performance = provider.GetRequiredService<PerformanceTracker>();
        var productivity = provider.GetRequiredService<ProductivityTracker>();

        Assert(bridge.IsAttached, "the bridge resolved detached");
        Assert(bridge.ModuleId == tool, $"the bridge follows '{bridge.ModuleId}', not '{tool}'");

        // Already in line, which only a resolve can show: an idle module on a scheduled tool is
        // standby, and E10 would otherwise sit in non-scheduled until the first transition.
        Assert(
            productivity.State == EquipmentState.Standby,
            $"E10 resolved {productivity.State}, not Standby");

        var missing = 0;

        bridge.MappingMissing += (_, _) => missing++;

        clock.Tick(TimeSpan.FromHours(2));
        Assert(
            performance.BeginTask(tool, "RECIPE-7", PerformanceTaskType.Process).IsAccepted,
            "the module could not begin its task");

        // The task type is the intent, so this needed no mapping at all.
        Assert(
            productivity.State == EquipmentState.Productive,
            $"a Process task left E10 in {productivity.State}, not Productive");

        clock.Tick(TimeSpan.FromHours(10));
        Assert(performance.Block(tool, PerformanceBlockedReason.Paused).IsAccepted, "the module could not be blocked");
        Assert(
            productivity.State == EquipmentState.Standby,
            $"a mapped Paused left E10 in {productivity.State}, not Standby");

        clock.Tick(TimeSpan.FromHours(2));

        // And the reason changing, which leaves the module blocked - the half a bridge watching only
        // the state would miss entirely.
        Assert(performance.Block(tool, PerformanceBlockedReason.SafetyThreshold).IsAccepted, "the reason could not change");
        Assert(
            productivity.State == EquipmentState.UnscheduledDowntime,
            $"an unmapped SafetyThreshold left E10 in {productivity.State}, not UnscheduledDowntime");

        Assert(missing == 1, $"{missing} mapping(s) reported missing, not one");

        clock.Tick(TimeSpan.FromHours(10));

        var report = productivity.Report();

        Assert(report.Total == TimeSpan.FromHours(24), $"the window is {report.Total}, not a day");
        Assert(report.Productive == TimeSpan.FromHours(10), $"productive came out {report.Productive}");
        Assert(report.Standby == TimeSpan.FromHours(4), $"standby came out {report.Standby}");
        Assert(
            report.UnscheduledDowntime == TimeSpan.FromHours(10),
            $"downtime came out {report.UnscheduledDowntime}");
        Assert(report.Failures == 1, $"{report.Failures} failure(s), not one");

        // Nobody touched the E10 tracker in any of that.
        Assert(
            report.NonScheduled + report.UnscheduledDowntime + report.ScheduledDowntime
            + report.Engineering + report.Standby + report.Productive == report.Total,
            "E10's six buckets do not add up to the window");
    }

    /// <summary>
    /// The E87-E94 join, out of the packed assemblies: a lot that waits for its boxes.
    /// </summary>
    /// <remarks>
    /// Worth a smoke check of its own because this join spans two package boundaries that a
    /// <c>ProjectReference</c> build cannot see - <c>MaterialFlow</c> gained a dependency on
    /// <c>ControlJobs</c> in this chapter, and a <c>.nuspec</c> that forgot it would restore and
    /// then fail here rather than in the suite.
    /// </remarks>
    private static async Task ControlJobCarrierResolvesAsync()
    {
        const string job = "CJ-1";
        const string left = "CAR-001";
        const string right = "CAR-002";

        var services = new ServiceCollection();

        services
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddCarrierEquipment(manager =>
            {
                foreach (var portId in (byte[])[1, 2])
                {
                    manager.AddPort(portId);
                    manager.SetServiceStatus(portId, inService: true);
                    manager.SetTransferState(portId, PortTransferState.ReadyToLoad);
                }
            })
            .AddControlJobs(jobs => jobs.Create(job, [left, right]))
            .AddControlJobCarrierBridge();

        await using var provider = services.BuildServiceProvider();

        var bridge = provider.GetRequiredService<ControlJobCarrierBridge>();
        var carriers = provider.GetRequiredService<CarrierManager>();
        var jobs = provider.GetRequiredService<ControlJobManager>();

        Assert(bridge.IsAttached, "the bridge resolved detached");
        Assert(jobs.Select(job).IsAccepted, "the job could not be selected");

        Arrive(1, left);

        // One box short, and this is the claim: a quorum, not the first carrier through the door.
        Assert(
            jobs.Find(job)!.State == ControlJobState.Selected,
            $"one carrier left the job {jobs.Find(job)!.State}, not Selected");

        var waiting = bridge.Check(job);

        Assert(!waiting.IsAccepted, "the material counted as ready with one carrier missing");
        Assert(
            waiting.Refused.TryGetValue(right, out var why) && why.Contains("has not arrived", StringComparison.Ordinal),
            $"the missing carrier was reported as '{(waiting.Refused.TryGetValue(right, out var text) ? text : "nothing")}'");

        Arrive(2, right);

        Assert(
            jobs.Find(job)!.State == ControlJobState.Executing,
            $"both carriers left the job {jobs.Find(job)!.State}, not Executing");

        Assert(bridge.ClaimCarriers(job).Count == 2, "the job could not claim both carriers");

        var stalls = 0;

        bridge.Stalled += (_, _) => stalls++;

        Assert(carriers.EndAccess(left).IsAccepted, "the first carrier could not be finished");
        Assert(carriers.EndAccess(right, stopped: true).IsAccepted, "the second carrier could not be stopped");

        // A stopped box does not quietly complete a lot, and it does not pass in silence either.
        Assert(stalls == 1, $"{stalls} stall(s) reported, not one");
        Assert(
            jobs.Find(job)!.State == ControlJobState.Executing,
            $"a stopped carrier left the job {jobs.Find(job)!.State}, not Executing");

        Assert(
            jobs.Command(job, ControlJobCommand.Abort).IsAccepted,
            "the host could not abort the job");

        Assert(
            jobs.Find(job)!.Completion == ControlJobCompletion.Aborted,
            $"the job ended {jobs.Find(job)!.Completion}, not Aborted");

        Assert(!bridge.Forget(job).IsAccepted, "a job was forgotten with its carriers still here");

        foreach (var portId in (byte[])[1, 2])
        {
            Assert(jobs.Find(job) is not null, "the job went before its last carrier");
            Assert(
                carriers.SetTransferState(portId, PortTransferState.ReadyToUnload).IsAccepted && carriers.RemoveCarrier(portId).IsAccepted,
                "a carrier could not be taken away");
        }

        Assert(jobs.Find(job) is null, "the job is still there and its carriers are not");

        void Arrive(byte portId, string carrierId)
        {
            Settle(carriers, portId, carrierId);
        }
    }

    /// <summary>The E94-E40 join, out of the packed assemblies: a lot that is over when its process jobs are.</summary>
    private static async Task ControlJobProcessResolvesAsync()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem()
            .UseInMemoryTransport()
            .AddProcessJobEquipment()
            .AddControlJobs()
            .AddControlJobProcessBridge();

        await using var provider = services.BuildServiceProvider();

        var bridge = provider.GetRequiredService<ControlJobProcessBridge>();
        var processes = provider.GetRequiredService<ProcessJobManager>();
        var jobs = provider.GetRequiredService<ControlJobManager>();
        var properties = new ControlJobProperties { Processing = [new ControlJobProcessing("PJ-1"), new ControlJobProcessing("PJ-2")] };

        Assert(!jobs.Create("CJ-1", properties).IsAccepted, "a control job listed process jobs nobody has");

        foreach (var processJobId in (string[])["PJ-1", "PJ-2"])
        {
            Assert(
                processes.Create(new ProcessJobDefinition { ProcessJobId = processJobId, RecipeId = "RECIPE" }).IsAccepted,
                $"{processJobId} was refused");
        }

        Assert(jobs.Create("CJ-1", properties).IsAccepted, "the control job was refused");
        Assert(jobs.Select("CJ-1").IsAccepted && jobs.MaterialReady("CJ-1").IsAccepted, "the control job would not run");
        Assert(bridge.BeginNext("CJ-1").ProcessJobs is ["PJ-1"], "the first process job was not begun");
        Assert(processes.SetupComplete("PJ-1").IsAccepted, "the first process job would not run");

        Assert(
            jobs.ProcessJobStatus!("PJ-1") is { State: 3, IsActive: true } && jobs.ProcessJobStatus("PJ-9") is null,
            "the control job does not know how far its process jobs are");

        var stopped = provider.GetRequiredService<ControlJobEquipment>()
            .PerformCommand!("CJ-1", ControlJobCommand.Stop, ControlJobAction.RemoveJobs);

        Assert(stopped.IsAccepted, $"the stop was refused: {stopped.Reason}");
        Assert(jobs.Find("CJ-1")!.State == ControlJobState.Executing, "the control job did not wait for its process job");
        Assert(processes.Find("PJ-2") is null, "the process job that had not started was kept");
        Assert(processes.StopComplete("PJ-1").IsAccepted, "the process job would not stop");
        Assert(jobs.Find("CJ-1")!.Completion == ControlJobCompletion.Stopped, "the control job did not end with its process job");
    }

    /// <summary>Puts a carrier on a port and has it agreed, the way a machine without a host does.</summary>
    private static void Settle(CarrierManager carriers, byte portId, string carrierId)
    {
        var proceed = new CarrierActionRequest { Action = CarrierActions.ProceedWithCarrier, CarrierId = carrierId };

        Assert(carriers.PlaceCarrier(portId).IsAccepted, $"{carrierId} could not be placed");
        Assert(carriers.ReadCarrierId(portId, carrierId).IsAccepted, $"{carrierId}'s label could not be read");
        Assert(carriers.Perform(proceed).IsAccepted, $"{carrierId}'s label could not be agreed");
        Assert(carriers.ReadSlotMap(carrierId, SmokeSlotMap(1, 1, 0, 1)).IsAccepted, $"{carrierId} could not be mapped");
        Assert(carriers.Perform(proceed).IsAccepted, $"{carrierId}'s slot map could not be agreed");
    }

    private static CarrierSlotState[] SmokeSlotMap(params int[] slots)
        => [.. slots.Select(static slot => slot == 0 ? CarrierSlotState.Empty : CarrierSlotState.CorrectlyOccupied)];

    /// <summary>
    /// Every state machine written down and read back, out of the packed assemblies.
    /// </summary>
    /// <remarks>
    /// Worth a check of its own because the snapshot types are the one part of this stack a
    /// consumer is expected to serialize itself - so they have to be reachable, public and
    /// settable from outside the assembly that defines them, which a ProjectReference build and an
    /// internals-free test suite both check less directly than a consumer does.
    /// </remarks>
    private static Task StateSurvivesARestartAsync()
    {
        var clock = new SmokeClock(new DateTimeOffset(2026, 3, 1, 6, 0, 0, TimeSpan.Zero));

        var carriers = new CarrierManager();

        carriers.AddPort(1);
        Assert(carriers.SetServiceStatus(1, inService: true).IsAccepted, "port 1 could not be put in service");
        Assert(carriers.SetTransferState(1, PortTransferState.ReadyToLoad).IsAccepted, "port 1 could not be readied");
        Settle(carriers, 1, "CAR-001");
        Assert(carriers.BeginAccess("CAR-001").IsAccepted, "CAR-001 could not be accessed");

        var restartedCarriers = new CarrierManager();

        restartedCarriers.AddPort(1);

        var carrierReport = restartedCarriers.Restore(carriers.Capture());

        Assert(carrierReport.IsAccepted, $"the carrier snapshot was refused: {carrierReport.Reason}");

        var box = restartedCarriers.FindCarrier("CAR-001");

        Assert(box is not null, "CAR-001 did not come back");
        Assert(box!.IdStatus == CarrierIdStatus.IdNotRead, $"CAR-001 came back {box.IdStatus}, not unread");
        Assert(
            box.AccessStatus == CarrierAccessStatus.CarrierStopped,
            $"CAR-001 came back {box.AccessStatus}, not stopped");

        // E94: a lot that was running ends the way an interruption ends.
        var jobs = new ControlJobManager();

        Assert(jobs.Create("CJ-1", ["CAR-001"]).IsAccepted, "CJ-1 could not be created");
        Assert(jobs.Create("CJ-2", ["CAR-002"]).IsAccepted, "CJ-2 could not be created");
        Assert(jobs.Select("CJ-1").IsAccepted, "CJ-1 could not be selected");
        Assert(jobs.MaterialReady("CJ-1").IsAccepted, "CJ-1's material could not become ready");

        var restartedJobs = new ControlJobManager();

        Assert(restartedJobs.Restore(jobs.Capture()).IsAccepted, "the control job snapshot was refused");
        Assert(
            restartedJobs.Find("CJ-1")!.Completion == ControlJobCompletion.Aborted,
            $"CJ-1 came back {restartedJobs.Find("CJ-1")!.Completion}, not aborted");
        Assert(restartedJobs.Queue.Count == 1, $"the queue came back with {restartedJobs.Queue.Count} job(s), not one");

        // And the two that answer the outage differently, which is this chapter's point.
        var performance = new PerformanceTracker(clock);

        performance.AddModule("PM1");
        Assert(performance.BeginTask("PM1", "RECIPE-7", PerformanceTaskType.Process).IsAccepted, "PM1 could not start");
        clock.Tick(TimeSpan.FromHours(2));

        var shift = new ProductivityTracker(clock);

        Assert(shift.MoveTo(EquipmentState.Productive).IsAccepted, "the tool could not go productive");
        clock.Tick(TimeSpan.FromHours(2));

        var modules = performance.Capture();
        var window = shift.Capture();

        clock.Tick(TimeSpan.FromHours(3));

        var restartedPerformance = new PerformanceTracker(clock);

        restartedPerformance.AddModule("PM1");

        var performanceReport = restartedPerformance.Restore(modules);
        var statistics = restartedPerformance.Statistics("PM1")!;

        Assert(
            performanceReport.Unaccounted == TimeSpan.FromHours(3),
            $"E116 reported {performanceReport.Unaccounted} unaccounted for, not three hours");
        Assert(statistics.TasksAbandoned == 1, $"{statistics.TasksAbandoned} task(s) abandoned, not one");
        Assert(
            statistics.TimeBusy == TimeSpan.FromHours(4),
            $"E116 kept {statistics.TimeBusy} of busy time, so the outage was charged to a state");

        var restartedShift = new ProductivityTracker(clock);
        var shiftReport = restartedShift.Restore(window);
        var report = restartedShift.Report();

        Assert(
            shiftReport.UnaccountedChargedTo == EquipmentState.UnscheduledDowntime,
            $"E10 charged the outage to {shiftReport.UnaccountedChargedTo}");
        Assert(
            report.Total == report.NonScheduled + report.UnscheduledDowntime + report.ScheduledDowntime
                + report.Engineering + report.Standby + report.Productive,
            "E10's six buckets stopped adding up to the window across a restart");

        return Task.CompletedTask;
    }

    /// <summary>A clock the smoke test moves by hand, so a day takes no time to measure.</summary>
    private sealed class SmokeClock(DateTimeOffset start) : TimeProvider
    {
        private long _stamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override DateTimeOffset GetUtcNow() => start.AddTicks(_stamp);

        public override long GetTimestamp() => _stamp;

        public void Tick(TimeSpan by) => _stamp += by.Ticks;
    }
}
