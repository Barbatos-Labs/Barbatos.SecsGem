// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Text;
using Barbatos.SecsGem;
using Barbatos.SecsGem.ControlPrograms;
using Barbatos.SecsGem.DataSets;
using Barbatos.SecsGem.Gem;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.ItemTransfer;
using Barbatos.SecsGem.Material;
using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.ProcessDefinitions;
using Barbatos.SecsGem.Recipes;
using Barbatos.SecsGem.Subsystems;
using Barbatos.SecsGem.WaferMap;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Samples.Equipment;

/// <summary>
/// A piece of GEM equipment: passive HSMS, two state models, and a machine to report on.
/// </summary>
/// <remarks>
/// <para>
/// Everything E30 asks for is in the <c>AddGemEquipment</c> call. The GEM layer establishes
/// communications, keeps the control state, answers the standard message set, lets the host define
/// its own reports, and refuses a remote command unless the host is actually in charge. What this
/// file declares is only what <em>this</em> machine has: its variables, its events, its alarm and
/// its commands.
/// </para>
/// <para>
/// Compare it with phase 3's version of this file, which wired four handlers by hand and still had
/// no idea whether it was communicating.
/// </para>
/// <code>
/// dotnet run --project samples/Barbatos.SecsGem.Samples.Equipment
/// dotnet run --project samples/Barbatos.SecsGem.Samples.Host -- --tcp
/// </code>
/// </remarks>
internal static class Program
{
    // The machine's own identifiers, named rather than scattered as literals.
    internal const uint ControlStateVariable = 1;
    internal const uint PressureVariable = 2;
    internal const uint ClockVariable = 4;
    internal const uint SpoolCountVariable = 5;
    internal const uint SpoolStartVariable = 6;
    internal const uint LotIdVariable = 10;
    internal const uint MessageReadEvent = 3_200;
    internal const uint SetpointConstant = 100;
    internal const uint RetryConstant = 101;
    internal const uint TransmitConstant = 102;
    internal const uint TimeFormatConstant = 103;
    internal const uint ProcessStartEvent = 1_000;
    internal const uint ProcessEndEvent = 1_001;
    internal const uint AlarmSetEvent = 2_000;
    internal const uint AlarmClearedEvent = 2_001;
    internal const uint OfflineEvent = 3_000;
    internal const uint LocalEvent = 3_001;
    internal const uint RemoteEvent = 3_002;
    internal const uint SpoolingActivatedEvent = 3_100;
    internal const uint SpoolingDeactivatedEvent = 3_101;
    internal const uint SpoolTransmitFailureEvent = 3_102;
    internal const uint DefaultReport = 5_000;
    internal const ulong PressureAlarm = 9_000;
    internal const uint PressureLimitEvent = 2_500;

    /// <summary>The chamber, as stream 14 names it.</summary>
    internal const string ChamberObject = "CH-1";

    /// <summary>And its type, which is this machine's own vocabulary rather than E5's.</summary>
    internal const string ChamberType = "Chamber";

    /// <summary>The chamber as stream 14 names it.</summary>
    internal static readonly ObjectName Chamber = new(ChamberType, ChamberObject);

    /// <summary>The carrier ID reader at this machine's load port: itself, and its one head.</summary>
    /// <returns>A reader with a tag in front of it.</returns>
    internal static SubsystemInMemoryService CarrierReader()
    {
        var reader = new SubsystemInMemoryService()
            .AddTarget("00", new SubsystemStatus("NE", "0", "IDLE", string.Empty))
            .AddTarget("01");

        reader.SetId("01", "FOUP-0042");
        reader.SetData("01", "LOT", "LOT-7   "u8.ToArray());
        reader.SetAttribute("01", "HeadID", "01");
        reader.SetAttribute("01", "HeadCondition", "NO");

        // Asked for every command but GetStatus, which the reader answers itself. Anything answered with
        // null is refused.
        reader.AnswerCommand = command =>
        {
            if (command.Name != SubsystemCommand.ChangeStateName)
            {
                return null;
            }

            var isMaintained = command.Parameters is [var state]
                && state.Format.IsText()
                && state.GetString() == SubsystemCommand.Maintenance;

            reader.SetStatus(command.TargetId, new SubsystemStatus("NE", "0", isMaintained ? "MANT" : "IDLE", string.Empty));

            return SubsystemReply.Done();
        };

        return reader;
    }

    /// <summary>The map of a wafer this machine has just finished with.</summary>
    /// <param name="lotId">The lot, which stands in for a wafer identifier here.</param>
    /// <returns>A three-by-four map as map data type 1.</returns>
    /// <remarks>
    /// Row data is the compact format: a row carries where its first bin is and which way it runs, so
    /// the bins themselves need no coordinates. The middle row is probed right to left, so it starts
    /// at the right and decreases.
    /// </remarks>
    internal static WaferMapRowData MapOf(string lotId)
        => new()
        {
            MaterialId = string.IsNullOrEmpty(lotId) ? "W01" : lotId,
            IdType = WaferMapIdType.WaferId,
            Rows =
            [
                new WaferMapRow { Start = new(0, 0), Bins = new byte[] { 1, 1, 2, 1 } },
                new WaferMapRow { Start = new(3, 1), IsDecreasing = true, Bins = new byte[] { 1, 4, 1, 1 } },
                new WaferMapRow { Start = new(0, 2), Bins = new byte[] { 1, 1, 1, 1 } },
            ],
        };

    private static async Task Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);

        builder.Logging.AddSimpleConsole(console =>
        {
            console.SingleLine = true;
            console.TimestampFormat = "HH:mm:ss.fff ";
        });

        builder.Services.AddSingleton<Chamber>();

        builder.Services
            .AddSecsGem(builder.Configuration, options =>
            {
                options.DeviceId = 7;
                options.Mode = HsmsConnectionMode.Passive;
                options.IpAddress = "127.0.0.1";
                options.Port = 5000;

                // Short enough to watch in a console. A fab would leave these at their defaults.
                options.LinkTestInterval = TimeSpan.FromSeconds(15);
            })
            .UseTcp()
            .AddGemEquipment(
                (model, provider) =>
                {
                    // The overload that takes the provider, because a status variable reads the
                    // machine and the machine is a service.
                    var chamber = provider.GetRequiredService<Chamber>();

                    model
                        // GEM's own variables, which the equipment reads from itself: the machine
                        // gives them numbers. The spool's are what a host looks at before S6F23.
                        .AddStandardVariable(ControlStateVariable, GemStandardVariable.ControlState)
                        .AddStandardVariable(ClockVariable, GemStandardVariable.Clock)
                        .AddStandardVariable(SpoolCountVariable, GemStandardVariable.SpoolCountActual)
                        .AddStandardVariable(SpoolStartVariable, GemStandardVariable.SpoolStartTime)
                        .AddStatusVariable(PressureVariable, "Pressure", () => SecsItem.F8(chamber.Pressure), "mbar", PressureLimitEvent)
                        .AddDataVariable(LotIdVariable, "LotId", () => SecsItem.A(chamber.LotId))

                        // Two that are about GEM and not about the chamber. The library sets them.
                        .AddStandardConstant(RetryConstant, GemStandardConstant.EstablishCommunicationsTimeout)
                        .AddStandardConstant(TransmitConstant, GemStandardConstant.MaxSpoolTransmit)
                        .AddStandardConstant(TimeFormatConstant, GemStandardConstant.TimeFormat)
                        .AddConstant(new GemEquipmentConstant
                        {
                            Id = SetpointConstant,
                            Name = "PressureSetpoint",
                            Units = "mbar",
                            Read = () => SecsItem.F8(chamber.Setpoint),

                            // Writable, with the range check where only the machine knows it. It is
                            // asked before any constant of the message is written, so the chamber does
                            // not follow a setpoint that comes with one the machine refuses.
                            Check = static item => item.FirstValueOrDefault<double>() is >= 100d and <= 2_000d,
                            Write = item =>
                            {
                                chamber.Setpoint = item.FirstValueOrDefault<double>();
                                return true;
                            },
                        })

                        // The variable list beside each event is what the event is *about*, which
                        // is what S1F23 asks and S1F24 answers. Not the same thing as the reports
                        // a host links to it with S2F35: this is the machine describing itself,
                        // and it does not change when the host changes its subscription. An event
                        // declared without one is an occurrence about nothing in particular, which
                        // S1F24 reports as an empty list rather than as a refusal to say.
                        .AddEvent(ProcessStartEvent, "ProcessStart", [LotIdVariable])
                        .AddEvent(ProcessEndEvent, "ProcessEnd", [LotIdVariable, PressureVariable])
                        .AddEvent(AlarmSetEvent, "PressureAlarmSet", [PressureVariable])
                        .AddEvent(AlarmClearedEvent, "PressureAlarmCleared", [PressureVariable])

                        // What a crossing of a host-set pressure limit is called. E30 leaves the
                        // event to the equipment because S2F45 carries no CEID: the limit is the
                        // host's and the name is the machine's.
                        .AddEvent(PressureLimitEvent, "PressureLimitCrossed", [PressureVariable])

                        // What an SFCD selects, which the in-memory half of the host sample has
                        // declared since stream 1 was finished and this half had not - so S1F5 and
                        // S1F7 came back empty over a socket and the host sample indexed into
                        // nothing. A form is the machine's own where a report is the host's: no
                        // S2F33 defines one and a re-establish does not clear it.
                        .AddStatusForm(1, ControlStateVariable, PressureVariable)

                        // What the operator and the host do to the control state, reported by the
                        // equipment itself: an off-line machine sends nothing, and the event that
                        // says it went is the one exception.
                        .AddControlStateEvents(OfflineEvent, LocalEvent, RemoteEvent)

                        // And what happens to the spool below. The first is the oldest message in it.
                        .AddSpoolEvents(SpoolingActivatedEvent, SpoolingDeactivatedEvent, SpoolTransmitFailureEvent)

                        // And that somebody has read what the host put on the terminal.
                        .AddMessageRecognitionEvent(MessageReadEvent)

                        // A default report, which a host is free to replace entirely with S2F33.
                        .AddReport(DefaultReport, ControlStateVariable, PressureVariable, LotIdVariable)

                        .AddAlarm(new GemAlarm
                        {
                            Id = PressureAlarm,
                            Text = "Chamber pressure outside the setpoint window",
                            SetEventId = AlarmSetEvent,
                            ClearEventId = AlarmClearedEvent,
                        })

                        // One command table for S2F21 and S2F41, because a machine that can be told
                        // to START has one START whichever of them the host sends.
                        .AddRemoteCommand("START", (context, _) =>
                        {
                            var lot = context.GetText("LOTID");

                            if (string.IsNullOrWhiteSpace(lot))
                            {
                                return ValueTask.FromResult(GemHostCommandAcknowledgement.InvalidParameter);
                            }

                            if (chamber.IsRunning)
                            {
                                return ValueTask.FromResult(GemHostCommandAcknowledgement.AlreadyInDesiredCondition);
                            }

                            chamber.Start(lot);

                            // Accepted and not finished. Completion arrives as ProcessEnd, which is
                            // what HCACK 4 promises - answering 0 here would tell the host a wafer
                            // had been processed before the chamber had pumped down.
                            return ValueTask.FromResult(GemHostCommandAcknowledgement.CompletionLater);
                        })

                        .AddRemoteCommand("STOP", (_, _) =>
                        {
                            if (!chamber.IsRunning)
                            {
                                return ValueTask.FromResult(GemHostCommandAcknowledgement.AlreadyInDesiredCondition);
                            }

                            chamber.Stop();
                            return ValueTask.FromResult(GemHostCommandAcknowledgement.Accepted);
                        })

                        // What reset 1 means on this machine: abandon the lot and go idle. S2F19's
                        // code is mostly the machine's own vocabulary, as a status form's is, so a
                        // host learns it from this machine's documentation. RIC calls 1 a power up
                        // reset, which is near enough. Decided in the handler, performed
                        // once S2F20 has gone out: a reset that dropped the link first would lose
                        // the answer the host is waiting for.
                        .AddReset(new GemReset
                        {
                            Code = 1,
                            Handler = (_, _) => ValueTask.FromResult(GemResetAcknowledgement.Ok),
                            AfterReply = (_, _) =>
                            {
                                chamber.Stop();
                                return ValueTask.CompletedTask;
                            },
                        });
                },
                builder.Configuration,
                gem =>
                {
                    gem.ModelName = "BRBTOS-1";
                    gem.SoftwareRevision = "0.1.0";
                    gem.EstablishCommunicationsRetryInterval = TimeSpan.FromSeconds(10);
                    gem.DefaultControlState = GemControlState.OnlineRemote;
                })

            // Stream 7, to a directory. Take this line out and the equipment stops answering S7
            // entirely - the connection reports S9F3 for it, which is the honest answer for a
            // machine that does not hold recipes. AddGemProcessPrograms() instead would hold them
            // in memory and lose them on a restart, which for the most used transfer in the stack
            // is the wrong default for anything but a simulator: a host that sent a recipe is
            // entitled to find it there after the controller is upgraded.
            .AddGemFileProcessPrograms(Path.Combine(AppContext.BaseDirectory, "programs-plain"))

            // The other half of stream 7, opt-in separately: S7F23 carries a recipe as structure
            // E5 defines - PPID, the model and revision it was written for, and a list of CCODE
            // commands - where S7F3 carries one as bytes this machine happens to understand.
            // Equipment may offer either half, both, or neither. Written down as the body S7F23
            // carries, so what is on the disk is what the wire said.
            .AddGemFileFormattedProcessPrograms(Path.Combine(AppContext.BaseDirectory, "programs-formatted"))

            // What a formatted recipe may hold here. A host reads it with S7F21, and every recipe
            // S7F23 stores or S7F31 asks about is checked against it, with the result in S7F27.
            .AddGemProcessCapabilities(new GemProcessCapabilities(
                "BRBTOS-1",
                "0.1.0",
                [
                    new GemProcessCommandSpecification(
                        12,
                        "SETPOINT",
                        [
                            new("ZONE", GemProcessParameterKind.Text) { IsRequired = true, Templates = ["ZONE-"] },
                            new("LEVEL", GemProcessParameterKind.Numeric)
                            {
                                IsRequired = true,
                                LowerLimit = 0,
                                UpperLimit = 400,
                                Units = "degC",
                            },
                        ]),
                    new GemProcessCommandSpecification(
                        13,
                        "RAMP",
                        [
                            new("RATE", GemProcessParameterKind.Numeric) { IsRequired = true, LowerLimit = 0, UpperLimit = 25 },
                            new("WAIT", GemProcessParameterKind.Boolean) { Default = false },
                        ]),
                ])
            {
                MaximumCommands = 100,
            })

            // And stream 2's service programs, which are not recipes: a host tells this machine to
            // RUN one and reads back what it produced. To a directory like everything else, and what
            // runs a program is set by the runner below rather than here, because that delegate is the machine's own wiring and not
            // something a container can supply - a store nobody told how to run one refuses every
            // S2F7, which is the honest default.
            //
            // The results are deliberately NOT on the disk. A result is what this machine
            // produced, and after a restart it has produced nothing - so S2F9 answers empty until
            // the host sends S2F7 again, and the program is still there to run. Watch for it in
            // the log line this store writes on the second start: "1 program(s) and no results".
            .AddGemFileServicePrograms(Path.Combine(AppContext.BaseDirectory, "service-programs"))

            // Which recipe is for which lot, as the host says. One file holds all of it.
            .AddGemFileProcessMatrix(Path.Combine(AppContext.BaseDirectory, "process-matrix"))

            // Terminal services: the host can put text in front of whoever is standing at the
            // machine. GemInMemoryTerminal keeps the messages and shows them to nobody, which is
            // all a sample can do - real equipment implements IGemTerminal over its HMI. Leave the
            // line out and stream 10 answers S9F3, which is the honest answer for a machine with
            // no screen rather than ACKC10 2 for every message.
            .AddGemTerminal()

            // Trace data collection: the host asks for a variable on an interval and the equipment
            // samples on its own clock. Nothing to register with it - a trace samples the status
            // variables declared above - so this line is the whole capability.
            .AddGemTraces()

            // Reports one request at a time, and traces of whole reports between two events:
            // stream 17, on the same reports that S2F33 defines.
            .AddGemDataReports()

            // Limits monitoring: a host sets the band it cares about for the pressure, and the
            // runner below asks the equipment to check it after every drift. Without the check,
            // nothing in this layer would ever notice - a status variable is a delegate it reads
            // on demand, not something it watches.
            .AddGemLimits()

            // Spooling to a directory, bounded by SpoolCapacity. Reports raised while no host is
            // listening are held, and handed over only when the host asks with S6F23 - it may also
            // tell the equipment to throw them away, which is a decision a host that has just come
            // up is entitled to. Until it has done one of the two, new reports go behind the old.
            //
            // AddGemSpooling() instead would hold them in memory: one word shorter, and it loses
            // them when this process stops. Worth trying the difference. Start this with no host
            // and wait a minute or two - the chamber's pressure wanders out of its window on its
            // own, and the alarm it raises with nobody to tell is what gets held. Then stop it,
            // look in spool/ beside the binary, and start it again: the log says how many records
            // it adopted, and SpoolStartTime is when the oldest alarm happened rather than when
            // this process did.
            .AddGemFileSpooling(Path.Combine(AppContext.BaseDirectory, "spool"))

            // Wafer mapping, which is a different standard in the same socket: E5 stream 12 rather
            // than E30, so it sits beside the GEM layer rather than inside it. It declares one
            // message - S12F19, the error report a host may send about a map - because every other
            // message in the stream is one this end sends. The runner below sends a map when a lot
            // finishes.
            .AddWaferMapEquipment()

            // Data sets, E5 stream 13: anything with a name that is read a block at a time, among them the
            // process programs too large for stream 7. A host opens the chamber's log below by its name, and
            // offers its own. To a directory, so that what a host sent is there after a restart.
            .AddDataSets(static provider => new DataSetFileStore(
                Path.Combine(AppContext.BaseDirectory, "datasets"),
                provider.GetService<ILogger<DataSetFileStore>>()))

            // And the tables of the same stream, which are rows of items under named columns.
            .AddDataTables(new SetpointTable())

            // And stream 18, which is this machine's carrier ID reader. A real one implements
            // ISubsystemService over the reader; this one is made of memory.
            .AddSubsystemEquipment(Program.CarrierReader())

            // And stream 8, which is firmware rather than recipes: what this machine starts from and what
            // it runs, for whoever asks. A real machine implements IControlProgramSource over the files
            // it boots from.
            .AddControlPrograms(new ControlProgramSource
            {
                BootProgram = new byte[] { 0x7F, 0x45, 0x4C, 0x46, 0x02, 0x01 },
                ExecutiveProgram = "etcher 1.4.2"u8.ToArray(),
            })

            // And stream 21, to a directory: an item a host sent is there after a restart. The host may read
            // the manual and not replace it.
            .AddItemTransferEquipment(static provider => new ItemFileStore(
                Path.Combine(AppContext.BaseDirectory, "items"),
                [ItemType.Writable(ItemType.UnformattedProcessProgram), ItemType.ReadOnly(ItemType.GemDocumentation)],
                provider.GetService<ILogger<ItemFileStore>>()))

            // And stream 15, recipes as E42 has them: attributes and a body. A host downloads one, has it
            // verified, selects it, and gets it back. To a directory, so that what a host sent and what it
            // selected are there after a restart. A recipe too large for one message goes by stream 13.
            .AddRecipeExecutor(static provider => new RecipeStore(
                Path.Combine(AppContext.BaseDirectory, "recipes"),
                provider.GetService<ILogger<RecipeStore>>())
            {
                Verifier = LargeRecipes.ChecksSteps,
            })

            // And stream 19, process definition elements as E139 has them. A host lists them, reads them and
            // sends its own in containers of stream 13, and has this machine verify and delete them.
            .AddPdeLibrary(static provider => provider.GetRequiredService<ElementLibrary>())
            .AddPdeExecutor(static provider => provider.GetRequiredService<ElementLibrary>())

            // And material status, the other stream a machine answers that GEM does not cover:
            // what it is holding, how long it still needs, and what the material at a port is called.
            // The runner below loads the lot into the inventory while it processes.
            .AddMaterialEquipment()

            // And object services with a provider, which is what makes this end able to answer
            // stream 14 rather than only ask: the runner below keeps the chamber object in step
            // with the chamber itself.
            .AddObjectProvider()
            .RunAsHostedService();

        builder.Services.AddSingleton<ILargeRecipeService>(static provider => new LargeRecipes(
            provider.GetRequiredService<IRecipeExecutor>(),
            provider.GetRequiredService<IDataSetStore>(),
            provider.GetRequiredService<DataSetPeer>,
            provider.GetRequiredService<RecipePeer>));

        builder.Services.AddSingleton(static provider => new ElementLibrary(
            provider.GetRequiredService<IDataSetStore>(),
            provider.GetRequiredService<DataSetPeer>));

        builder.Services.AddHostedService<ChamberRunner>();

        var app = builder.Build();

        var connection = app.Services.GetRequiredService<HsmsConnection>();
        var equipment = app.Services.GetRequiredService<GemEquipment>();

        // What S1F10 reports, a code for each port. Set here rather than in the model because TSIP and
        // TSOP are not variables: no SVID names them and no report can carry them.
        equipment.AnswerMaterialTransferStatus =
            () => new GemMaterialTransferStatus(GemInputPortStatus.Preparing, GemOutputPortStatus.Idle);

        connection.StateChanged += (_, state) => Console.WriteLine($"   [link]    {state}");
        equipment.CommunicationStateChanged += (_, state) => Console.WriteLine($"   [comms]   {state}");

        equipment.ControlStateChanged += (_, state) => Console.WriteLine($"   [control] {state}");

        // Where a machine that should remember them past a restart saves its options.
        equipment.ConstantsChanged += (_, change) => Console.WriteLine($"   [constants] the host set {string.Join(", ", change.ConstantIds)}");

        Console.WriteLine("Barbatos.SecsGem - GEM equipment (passive) on 127.0.0.1:5000, device 7");
        Console.WriteLine("Waiting for a host. Ctrl+C to stop.");
        Console.WriteLine();

        await app.RunAsync();
    }
}

/// <summary>The machine: a little state and a pressure that drifts.</summary>
internal sealed class Chamber
{
    private readonly Random _random = new(Seed: 20_261_115);

    /// <summary>Gets the chamber pressure, in millibars.</summary>
    public double Pressure { get; private set; } = 1_013.25d;

    /// <summary>Gets or sets the pressure the recipe asks for.</summary>
    public double Setpoint { get; set; } = 1_013.25d;

    /// <summary>Gets the lot currently loaded, or an empty string.</summary>
    public string LotId { get; private set; } = string.Empty;

    /// <summary>Gets a value indicating whether a lot is being processed.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>Gets a value indicating whether the pressure has wandered out of its window.</summary>
    public bool IsOutOfRange => Math.Abs(Pressure - Setpoint) > 50d;

    /// <summary>Loads a lot and starts processing it.</summary>
    /// <param name="lotId">The lot.</param>
    public void Start(string lotId)
    {
        LotId = lotId;
        IsRunning = true;
    }

    /// <summary>Stops processing.</summary>
    public void Stop() => IsRunning = false;

    /// <summary>Moves the pressure a little, the way a real one does.</summary>
    public void Drift() => Pressure += (_random.NextDouble() - 0.45d) * 40d;
}

/// <summary>
/// Drives the machine, and reports what it does.
/// </summary>
/// <remarks>
/// Note what is <em>not</em> here: no check on whether the link is up, no check on whether an event
/// is enabled, no decision about which reports to attach. <c>TriggerEventAsync</c> answers all
/// three and returns <see langword="false"/> when there was nothing to send, because a host that
/// disabled an event has said it does not want it and that is not a fault worth handling.
/// </remarks>
internal sealed class ChamberRunner(
    GemEquipment equipment,
    WaferMapEquipment mapping,
    MaterialEquipment material,
    IMaterialSource inventory,
    IDataSetStore dataSets,
    IItemStore items,
    IRecipeExecutor recipes,
    IGemServiceProgramStore servicePrograms,
    IGemProcessProgramStore programs,
    IObjectProvider objects,
    Chamber chamber,
    ILogger<ChamberRunner> logger) : BackgroundService
{
    /// <summary>Where a lot sits while it is being processed, in this machine's own numbering.</summary>
    private const byte ProcessLocation = 1;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var alarmRaised = false;

        // One recipe for stream 15. Only if there is none, so that one a host has replaced stays replaced.
        await recipes.DownloadAsync(
            new Recipe { Specification = "PROD>ETCH-7>", Body = RecipeBody.FromText("STEP 1: pump down\nSTEP 2: etch 40s\n") },
            mayOverwrite: false,
            stoppingToken);

        // What running a service program means on this machine, set here because it is the one
        // thing about the store that a directory cannot hold: a run is what the machine DOES, and
        // the store keeps the bytes rather than the behaviour. A real machine would hand them
        // to whatever interprets them; this one reports what it was given.
        if (servicePrograms is GemFileServiceProgramStore runnable)
        {
            runnable.Run = (id, program) =>
            {
                using var results = SecsItem.A($"{id}: {program.Length} bytes, exit 0");
                return GemServiceProgramRun.Completed(results);
            };
        }

        // Two items for stream 21. The store takes a manual from this application and from nobody else. The
        // program is put there only if there is none, so that one a host has replaced stays replaced.
        if (items is ItemFileStore itemFiles)
        {
            await itemFiles.PutAsync(
                new Item
                {
                    Type = ItemType.GemDocumentation,
                    Id = "gem-manual.txt",
                    Content = ItemContent.FromText("This machine implements stream 21."),
                },
                stoppingToken);

            if (!(await itemFiles.GetAsync(ItemType.UnformattedProcessProgram, "RECIPE-7", stoppingToken)).IsAccepted)
            {
                await itemFiles.PutAsync(
                    new Item
                    {
                        Type = ItemType.UnformattedProcessProgram,
                        Id = "RECIPE-7",
                        Version = "2026122608300000",
                        Content = ItemContent.FromText("STEP 1: pump down\nSTEP 2: etch 40s\n"),
                    },
                    stoppingToken);
            }
        }

        // One data set for a host to read, a record for each entry. Stream 13 has no message that lists what
        // there is, so a host has to know the name.
        if (dataSets is DataSetFileStore store && !(await store.GetAsync("CHAMBER-LOG", stoppingToken)).IsAccepted)
        {
            await store.PutAsync(
                new DataSet
                {
                    Name = "CHAMBER-LOG",
                    Content = DataSetContent.FromRecords(["08:30 pump down", "08:41 23.9 degC, 4.1 mTorr", "08:55 vent"]),
                },
                stoppingToken);
        }

        // The machine as objects, for stream 14: a chamber with two attributes. The type and the
        // names are this machine's own - E5 does not define object types, which is why no library
        // can - and a host that asks S14F5 finds them without being told they exist.
        if (objects is ObjectInMemoryProvider model)
        {
            model.Add(Program.Chamber);
            model.Set(Program.Chamber, "Pressure", SecsItem.F8(chamber.Pressure));
            model.Set(Program.Chamber, "Setpoint", SecsItem.F8(chamber.Setpoint));
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            // Whoever stands at this machine looks at the terminal every three seconds.
            if (await equipment.RecognizeMessageAsync(0, stoppingToken))
            {
                logger.LogInformation("The host knows that its message was read.");
            }

            chamber.Drift();

            // The object model follows the machine rather than being a copy of it taken once: a
            // host reading CH-1 Pressure over stream 14 should see what the pressure is now.
            if (objects is ObjectInMemoryProvider current)
            {
                current.Set(Program.Chamber, "Pressure", SecsItem.F8(chamber.Pressure));
                current.Set(Program.Chamber, "Setpoint", SecsItem.F8(chamber.Setpoint));
            }

            // The moment a value changed, which is the moment to check it against whatever band
            // the host asked about. Reports nothing until a host has set one.
            await equipment.CheckLimitsAsync(Program.PressureVariable, stoppingToken).ConfigureAwait(false);

            if (chamber.IsOutOfRange != alarmRaised)
            {
                alarmRaised = chamber.IsOutOfRange;

                var sent = alarmRaised
                    ? await equipment.SetAlarmAsync(Program.PressureAlarm, stoppingToken).ConfigureAwait(false)
                    : await equipment.ClearAlarmAsync(Program.PressureAlarm, stoppingToken).ConfigureAwait(false);

                logger.LogInformation(
                    "Pressure alarm {State} at {Pressure:F2} mbar (reported: {Sent}).",
                    alarmRaised ? "set" : "cleared",
                    chamber.Pressure,
                    sent);
            }

            if (!chamber.IsRunning)
            {
                continue;
            }

            // Which program does this lot need? The host may know and this machine not, so it asks, and
            // keeps what it is sent. No answer is not a fault: the lot runs on what the operator picked.
            if (equipment.IsCommunicating)
            {
                try
                {
                    if (await equipment.HostProcessPrograms.RequestForMaterialAsync(chamber.LotId, stoppingToken) is { } sent)
                    {
                        var kept = await programs.SaveAsync(sent.ProgramId, sent.Body, stoppingToken);

                        logger.LogInformation("The host sent {Program} (kept: {Kept}).", sent, kept);
                    }
                    else
                    {
                        logger.LogInformation("The host has no program for {LotId}.", chamber.LotId);
                    }
                }
                catch (SecsException exception)
                {
                    logger.LogWarning("The host was not asked for a program, or did not answer: {Reason}", exception.Message);
                }
            }

            // The lot is in the chamber, so it is in the inventory: a host that asks S3F1 while
            // this one is running should see it rather than an empty machine.
            if (inventory is MaterialInMemorySource holdings)
            {
                holdings.Load(ProcessLocation, chamber.LotId, quantity: 25);
            }

            if (await equipment.TriggerEventAsync(Program.ProcessEndEvent, stoppingToken).ConfigureAwait(false))
            {
                logger.LogInformation("Reported ProcessEnd for {LotId}.", chamber.LotId);
            }

            // The same event in S6F3, with every value named. A machine sends one form or another,
            // which is GemOptions.EventReportForm; this one sends both so that a host can see the
            // difference, and only to a host that is listening, because a second report of every
            // event would double what the spool holds.
            if (equipment.IsCommunicating
                && await equipment.SendDiscreteVariableDataAsync(Program.ProcessEndEvent, stoppingToken).ConfigureAwait(false))
            {
                logger.LogInformation("Reported ProcessEnd for {LotId} on S6F3, by name.", chamber.LotId);
            }

            // And the map of what was just probed. Stream 12 runs the other way round from GEM:
            // this end sends and the host answers, so unlike a report there is nothing to spool
            // and nobody to hold it for. With no host there is nothing to send it to, which is
            // what IsCommunicating is being asked here.
            if (equipment.IsCommunicating)
            {
                try
                {
                    var taken = await mapping
                        .SendRowDataAsync(Program.MapOf(chamber.LotId), stoppingToken)
                        .ConfigureAwait(false);

                    logger.LogInformation("Sent the wafer map for {LotId} (MDACK: {Taken}).", chamber.LotId, taken);
                }
                catch (SecsException exception)
                {
                    // A host that has not registered stream 12 answers S9F3 and never a secondary,
                    // so this is a SecsRefusedException. Worth logging and not worth stopping over:
                    // the wafers keep coming either way.
                    logger.LogWarning("The host did not take the wafer map: {Reason}", exception.Message);
                }

                // And the other name of the lot, the one on its cassette's tag. A host that has only
                // one of the two would take what comes out of this machine for something else.
                try
                {
                    var taken = await material
                        .EquateAsync(chamber.LotId, $"TAG-{chamber.LotId}", stoppingToken)
                        .ConfigureAwait(false);

                    logger.LogInformation("Told the host the tag of {LotId} (ACKC3: {Taken}).", chamber.LotId, taken);
                }
                catch (SecsException exception)
                {
                    logger.LogWarning("The host did not take the lot's other name: {Reason}", exception.Message);
                }
            }

            if (inventory is MaterialInMemorySource emptying)
            {
                emptying.Unload(ProcessLocation);
            }

            chamber.Stop();
        }
    }
}
