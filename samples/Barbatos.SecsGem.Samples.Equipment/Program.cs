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
    internal const uint LotIdVariable = 10;
    internal const uint SetpointConstant = 100;
    internal const uint ProcessStartEvent = 1_000;
    internal const uint ProcessEndEvent = 1_001;
    internal const uint AlarmSetEvent = 2_000;
    internal const uint AlarmClearedEvent = 2_001;
    internal const uint DefaultReport = 5_000;
    internal const ulong PressureAlarm = 9_000;
    internal const uint PressureLimitEvent = 2_500;

    /// <summary>The chamber, as stream 14 names it.</summary>
    internal const string ChamberObject = "CH-1";

    /// <summary>And its type, which is this machine's own vocabulary rather than E5's.</summary>
    internal const string ChamberType = "Chamber";

    /// <summary>The map of a wafer this machine has just finished with.</summary>
    /// <param name="lotId">The lot, which stands in for a wafer identifier here.</param>
    /// <returns>A three-by-four map as map data type 1.</returns>
    /// <remarks>
    /// Row data is the compact format: a row carries its number, the column its first bin belongs
    /// to and the step between bins, so the bins themselves need no coordinates. The middle row is
    /// probed right to left, which is what an increment of -1 says - and the easiest field in
    /// stream 12 to lose by writing it unsigned.
    /// </remarks>
    internal static WaferMapRowData MapOf(string lotId)
        => new()
        {
            MaterialId = string.IsNullOrEmpty(lotId) ? "W01" : lotId,
            IdType = WaferMapIdType.WaferId,
            Rows =
            [
                new WaferMapRow { Row = 0, StartColumn = 0, Increment = 1, Bins = new byte[] { 1, 1, 2, 1 } },
                new WaferMapRow { Row = 1, StartColumn = 3, Increment = -1, Bins = new byte[] { 1, 4, 1, 1 } },
                new WaferMapRow { Row = 2, StartColumn = 0, Increment = 1, Bins = new byte[] { 1, 1, 1, 1 } },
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
                        .AddStatusVariable(ControlStateVariable, "ControlState", () => SecsItem.U1((byte)chamber.ControlState))
                        .AddStatusVariable(PressureVariable, "Pressure", () => SecsItem.F8(chamber.Pressure), "mbar", PressureLimitEvent)
                        .AddDataVariable(LotIdVariable, "LotId", () => SecsItem.A(chamber.LotId))

                        .AddConstant(new GemEquipmentConstant
                        {
                            Id = SetpointConstant,
                            Name = "PressureSetpoint",
                            Units = "mbar",
                            Read = () => SecsItem.F8(chamber.Setpoint),

                            // Writable, with the range check where only the machine knows it.
                            Write = item =>
                            {
                                var candidate = item.FirstValueOrDefault<double>();

                                if (candidate is < 100d or > 2_000d)
                                {
                                    return false;
                                }

                                chamber.Setpoint = candidate;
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

            // And the matrix store, which gets a directory of its own above all the others: a
            // matrix coming back from S7F5 as a plain process program is exactly what keeping the
            // two stores apart prevents, and on a disk their records look alike. The extensions
            // differ too, so a wrong path finds nothing rather than somebody else's recipes.
            .AddGemFileProcessProgramMatrices(Path.Combine(AppContext.BaseDirectory, "programs-matrix"))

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

            // Limits monitoring: a host sets the band it cares about for the pressure, and the
            // runner below asks the equipment to check it after every drift. Without the check,
            // nothing in this layer would ever notice - a status variable is a delegate it reads
            // on demand, not something it watches.
            .AddGemLimits()

            // Spooling to a directory, bounded by SpoolCapacity. Reports raised while no host is
            // listening are held, and handed over only when the host asks with S6F23 - it may also
            // tell the equipment to throw them away, which is a decision a host that has just come
            // up is entitled to.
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

            // Data set transfer, E5 stream 13: the one stream where this end answers everything
            // and starts nothing. There is no message for "I have a new data set", so the runner
            // below puts one in the store and the host finds it by asking.
            // To a directory, like the spool and the recipes: a data set is whatever the two
            // ends agreed it is - DSDATA is defined nowhere - so this machine cannot
            // regenerate one a host sent, and losing it on a restart would mean asking for it
            // again.
            .AddDataSetFileEquipment(Path.Combine(AppContext.BaseDirectory, "datasets"))

            // And stream 18, which is this machine's own sub-parts: the chamber and the load lock,
            // each commandable and readable on its own. Six primaries arrive here and two go the
            // other way - the events and alarms a sub-part raises - so this is the second stream
            // in the stack where both ends send.
            .AddSubsystemEquipment()

            // And stream 8, which is firmware rather than recipes: the same transfer design as
            // stream 7 above, for a different kind of program. Six primaries arrive here and this
            // end sends none - stream 8 and stream 13 are the two one-way streams in the stack.
            // And to a directory, which matters more here than anywhere: a machine that came
            // back from a power cut with no boot program would need a host to send its firmware
            // before it could run.
            .AddControlProgramFileEquipment(Path.Combine(AppContext.BaseDirectory, "programs"))

            // And stream 21, which is the opposite arrangement to the two above it: every row
            // travels either way, so there is one registration and this machine calls the same one
            // the host does. It is a peer, not an equipment - which means it needs a store even
            // though this sample never initiates a transfer, because the host may ask it for a
            // directory. The runner below puts two items in for that question to find.
            // And to a directory at this end. Stream 21 is the one stream in this stack where
            // EITHER end may be the one that was switched off, because both call the same
            // registration - so a durable store is not an equipment's privilege here.
            .AddItemFileTransfer(Path.Combine(AppContext.BaseDirectory, "items"))

            // And stream 15, which goes the way streams 8 and 13 do: nine primaries arrive here and
            // this end sends none. A recipe is bytes with a namespace, because PPBODY is stream 7's
            // own defined B - the firmest payload footing in this stack.
            //
            // To a directory, like the spool above and for a sharper reason: a recipe is the one
            // thing in this stack a host would least like to send twice, and AddRecipeEquipment()
            // would hold them in memory and lose the lot on a restart. Worth trying the same
            // experiment the spool gets - start this, let the host sample send its recipe, stop it,
            // look in recipes/ beside the binary, and start it again. The log says how many it
            // adopted, the seeding below finds the recipe already there and does nothing, and a
            // host that asks gets the bytes it sent to the process before this one.
            .AddRecipeFileEquipment(Path.Combine(AppContext.BaseDirectory, "recipes"))

            // And material status, the other stream a machine answers that GEM does not cover:
            // five questions about what it is holding, and four reports of its own. The runner
            // below loads the lot into the inventory while it processes and reports it moving out.
            .AddMaterialEquipment()

            // And object services with a provider, which is what makes this end able to answer
            // stream 14 rather than only ask: the runner below keeps the chamber object in step
            // with the chamber itself.
            .AddObjectProvider()
            .RunAsHostedService();

        builder.Services.AddHostedService<ChamberRunner>();

        var app = builder.Build();

        var connection = app.Services.GetRequiredService<HsmsConnection>();
        var equipment = app.Services.GetRequiredService<GemEquipment>();

        // What S1F10 reports: two strings with no vocabulary anywhere in the reference, so they are
        // this machine's own words. Set here rather than in the model because TSIP and TSOP are not
        // variables - no SVID names them and no report can carry them.
        equipment.AnswerMaterialTransferStatus =
            () => new GemMaterialTransferStatus("READY", "IDLE");

        connection.StateChanged += (_, state) => Console.WriteLine($"   [link]    {state}");
        equipment.CommunicationStateChanged += (_, state) => Console.WriteLine($"   [comms]   {state}");
        equipment.ControlStateChanged += (_, state) => Console.WriteLine($"   [control] {state}");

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

    /// <summary>Gets the GEM control state, as a status variable reports it.</summary>
    public byte ControlState { get; set; } = (byte)GemControlState.OnlineRemote;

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
    SubsystemEquipment subsystems,
    ISubsystemStore subsystemStore,
    IControlProgramStore controlPrograms,
    IItemStore items,
    IRecipeStore recipes,
    IGemServiceProgramStore servicePrograms,
    IObjectProvider objects,
    Chamber chamber,
    ILogger<ChamberRunner> logger) : BackgroundService
{
    /// <summary>Where a lot sits while it is being processed, in this machine's own numbering.</summary>
    private const uint ProcessLocation = 1;

    /// <summary>And where it goes when it is done.</summary>
    private const uint UnloadLocation = 2;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var alarmRaised = false;

        // A control program this machine already runs, for a host to find with S8F11 and fetch
        // with S8F5. Stream 8 has no message that announces one, so it goes in from configuration
        // and waits to be asked - and the bytes are the program, not an encoded item, which is
        // where stream 8 and stream 13 part company. (The data set that makes the other half of
        // that comparison is seeded further down, with the rest of stream 13.)
        // And seeded through the store, which for stream 8 is not a convenience but the only way
        // a program with a REVISION gets in: S8F3 sends one with no name, and S8F7, which names
        // one, carries no SOFTREV. Asked for first, so a restart leaves whatever is already on
        // the disk.
        if (controlPrograms is ControlProgramFileStore firmware)
        {
            if (!firmware.Has("BOOT-A"))
            {
                await firmware.AddAsync(
                    "BOOT-A",
                    new byte[] { 0x7F, 0x45, 0x4C, 0x46, 0x02, 0x01 },
                    "1.4.2",
                    stoppingToken);
            }

            // Four bytes a block, so a host's S8F9 gets the six back in two. Configuration and not
            // anything a host said, so it is set on every start and never written down; a real
            // machine leaves the default.
            firmware.BlockSize = 4;
        }

        // One recipe in two namespaces for stream 15. Stream 15 has no message announcing one
        // either, so a host finds the namespaces with S15F1 and then asks S15F3 for the recipes in
        // each - which this store answers out of its index, with each recipe's byte count and its
        // attributes. That row used to be the gap a user of this stream felt first: its reply
        // carries three names the dictionary does not define, and it was refused for its SHAPE
        // until S7F36 turned out to settle the nesting.
        //
        // Through the transactions rather than through a back door, because the store behind this
        // one is a RecipeFileStore and a durable store has no Add: a recipe gets in by being
        // granted and sent, which is what a host does. Each step asks first, so a second start
        // over a directory that already has these leaves them exactly as the last host left them -
        // and a seed that overwrote a recipe somebody downloaded would make the durability above
        // worthless.
        if ((await recipes.LoadAsync("PROD", "ETCH-7", stoppingToken)).Acknowledgement
            != RecipeAcknowledgement.Accepted)
        {
            var seed = Encoding.ASCII.GetBytes("STEP 1: pump down\nSTEP 2: etch 40s\n");

            await recipes.CreateNamespaceAsync("PROD", stoppingToken);
            await recipes.RequestDownloadAsync(
                new RecipeDownloadRequest { Namespace = "PROD", Id = "ETCH-7", Length = (uint)seed.Length },
                stoppingToken);

            await recipes.SaveAsync("PROD", "ETCH-7", seed, stoppingToken);
        }

        // What a NAMESPACE is, which S15F51 reports and no row in the reference sets. So this is
        // the store's own door and the only one there is - stream 21's position for an item
        // attribute, where S21F3 asks and nothing writes. Set on every start rather than written
        // down, because it is this machine's configuration and not anything a host said: the same
        // reason the service program store does not persist its Run delegate. Unconditional for
        // that reason too - there is nothing on a disk for it to overwrite.
        if (recipes is RecipeFileStore configured)
        {
            configured.SetNamespaceAttribute(
                "PROD",
                "DESCRIPTION",
                SecsItem.A("the recipes this tool runs in production"));

            // And the version S15F4 and S15F36 both report, which no row of stream 15 sets - a
            // host sets one with S20F11, and this is the machine's own door for a recipe it was
            // seeded with. Written down, unlike the attribute above: a version follows a body a
            // host sent, so a restart cannot put it back out of configuration. Set only if the
            // recipe has none, for the reason the seed asks first.
            if (configured.Version("PROD", "ETCH-7") is null)
            {
                await configured.SetVersionAsync(
                    "PROD",
                    "ETCH-7",
                    RecipeVersion.FromText("1.4.2"),
                    stoppingToken);
            }

            // What makes a recipe valid, which S15F43 asks and E5 never defines. Set on every start
            // and never written down, like the service program Run delegate below: it is what the
            // machine does, not anything a host said. An empty body is the one thing this tool
            // refuses to run, and it is not an attribute, so the verdict names none.
            configured.Validator = context => new RecipeValidation { IsValid = !context.Recipe.IsEmpty };

            // How much recipe body each namespace may hold, which S15F39 reports in bytes. Set on
            // every start and never written down: it is this machine's configuration, like the
            // validator, and what it is measured against - the recipes - is on the disk already.
            configured.NamespaceCapacity = 16 * 1024 * 1024;

            // The auto-select flag is NOT set here, on purpose: a host sets it at S15F41 and the
            // store writes it down, so seeding one would overwrite what the last host asked for -
            // the reason the recipe seed above asks first.
        }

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

        // And the empty one, which the host sample deletes and this puts back - a namespace with
        // no recipes in it is the one piece of this seeding a restart cannot infer from a record.
        await recipes.CreateNamespaceAsync("DEV", stoppingToken);

        // Two items for stream 21, which likewise has no message that announces one: a host finds
        // them with S21F1 and reads their attributes with S21F3. They are seeded with attributes
        // and no contents, which is a shape only this stream has - an item can be listed and
        // described before anybody has sent its bytes, because the directory, the attributes and
        // the data are three separate transactions.
        if (items is ItemFileStore inventoryOfItems)
        {
            // Through the store again, and here it is the only way an item gets ATTRIBUTES: S21F3
            // asks for them and no row of the stream sets one. The host sample deletes an item
            // before it finishes, so asking first is what puts that one back after a restart while
            // leaving everything else as it was found.
            if (inventoryOfItems.Find("RECIPE-7") is null)
            {
                using var revision = SecsItem.A("1.4.2");
                using var steps = SecsItem.U4(3);

                await inventoryOfItems.AddAsync(
                    new Item { Id = "RECIPE-7", Type = "recipe", Length = 3 },
                    attributes:
                    [
                        new ItemAttribute { Name = "Revision", Value = revision },
                        new ItemAttribute { Name = "Steps", Value = steps },
                    ],
                    cancellationToken: stoppingToken);
            }

            if (inventoryOfItems.Find("LOG-2026-11-21") is null)
            {
                // Disposed here where the in-memory store's could not be, because this store copies
                // what it is given into a record - the ownership question a durable store answers.
                using var lines = SecsItem.U4(0);

                await inventoryOfItems.AddAsync(
                    new Item { Id = "LOG-2026-11-21", Type = "log" },
                    attributes: [new ItemAttribute { Name = "Lines", Value = lines }],
                    cancellationToken: stoppingToken);
            }
        }

        // The machine's sub-parts, which stream 18 has no message to create - so they come from
        // configuration here, the way ports and modules do everywhere else in this repository.
        // One is named and one is numbered, because SSID has no dictionary entry and a real fab
        // has both kinds of machine on the floor.
        if (subsystemStore is SubsystemInMemoryStore parts)
        {
            parts.Add(SubsystemId.Named("CHAMBER-A"), "Process chamber A", "Idle");
            parts.Set(SubsystemId.Named("CHAMBER-A"), 1001, "23.9");
            parts.Set(SubsystemId.Named("CHAMBER-A"), 1002, "4.1", isReadOnly: true);

            parts.Add(SubsystemId.Numbered(2), "Load lock", "Vented");

            parts.SetCodeCondition(new SubsystemCodeCondition
            {
                TargetId = "READER-1",
                Acknowledgement = SubsystemAcknowledgement.Accepted,
                MaterialId = "W01-2026",
                Status = 0,
                Condition = "read first time",
            });

            parts.AnswerCommand = command => new SubsystemCommandResult
            {
                Subsystem = command.Subsystem,

                // PUMP is slow, so it is accepted and not claimed as finished - which is what
                // HCACK 4 is for, and the code in this stream most easily read backwards.
                Acknowledgement = command.Command == "PUMP"
                    ? SubsystemCommandAcknowledgement.CompletionLater
                    : SubsystemCommandAcknowledgement.InvalidCommand,
            };
        }

        // One data set for a host to fetch, and seeded through the store rather than through a
        // transaction because stream 13 has no message that announces one. Asked for first, so a
        // second start over the same directory leaves whatever the last host left - a seed that
        // overwrote a data set somebody had sent would make the durability above worthless.
        if (dataSets is DataSetFileStore store && !store.Has(41u))
        {
            using var log = SecsItem.L(
                SecsItem.A("chamber-log"),
                SecsItem.U4(1, 2, 3, 4),
                SecsItem.A("23.9 degC, 4.1 mTorr"));

            await store.AddAsync(41u, DataSetPayload.From(log), length: 64, stoppingToken);
        }

        // The machine as objects, for stream 14: a chamber with two attributes. The type and the
        // names are this machine's own - E5 does not define object types, which is why no library
        // can - and a host that asks S14F13 finds them without being told they exist.
        if (objects is ObjectInMemoryProvider model)
        {
            model.Add(Program.ChamberObject, Program.ChamberType);
            model.Set(Program.ChamberObject, "Pressure", SecsItem.F8(chamber.Pressure));
            model.Set(Program.ChamberObject, "Setpoint", SecsItem.F8(chamber.Setpoint));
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

            chamber.Drift();
            chamber.ControlState = (byte)equipment.ControlState;

            // The object model follows the machine rather than being a copy of it taken once: a
            // host reading CH-1 Pressure over stream 14 should see what the pressure is now.
            if (objects is ObjectInMemoryProvider current)
            {
                current.Set(Program.ChamberObject, "Pressure", SecsItem.F8(chamber.Pressure));
                current.Set(Program.ChamberObject, "Setpoint", SecsItem.F8(chamber.Setpoint));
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

                // The same alarm again, about the chamber as a sub-part rather than about the
                // machine: stream 5 says this tool has a problem and stream 18 says which part of
                // it does. The second is the half of stream 18 this end initiates, and the same
                // message carries the clear.
                if (equipment.IsCommunicating)
                {
                    try
                    {
                        await subsystems.ReportAlarmAsync(
                            new SubsystemAlarm
                            {
                                Subsystem = SubsystemId.Named("CHAMBER-A"),
                                AlarmId = (uint)Program.PressureAlarm,
                                IsSet = alarmRaised,
                                Category = SubsystemAlarmCategory.ParameterControlError,
                                Text = "Chamber pressure out of range",
                            },
                            stoppingToken).ConfigureAwait(false);
                    }
                    catch (SecsException exception)
                    {
                        // A host that never registered stream 18 answers S9F3 and no secondary, so
                        // this end waits out T3. Worth logging and not worth stopping over.
                        logger.LogWarning("The host did not take the subsystem alarm: {Reason}", exception.Message);
                    }
                }
            }

            if (!chamber.IsRunning)
            {
                continue;
            }

            // The lot is in the chamber, so it is in the inventory: a host that asks S3F1 while
            // this one is running should see it rather than an empty machine.
            if (inventory is MaterialInMemorySource holdings)
            {
                holdings.Load(chamber.LotId, ProcessLocation, quantity: 25);
            }

            // And the chamber's own state follows the chamber, so a host asking S18F3 sees what
            // the part is doing rather than what the machine is doing.
            if (subsystemStore is SubsystemInMemoryStore running)
            {
                running.SetState(SubsystemId.Named("CHAMBER-A"), "Processing");
                running.Set(SubsystemId.Named("CHAMBER-A"), 1001, chamber.Pressure.ToString("F2", CultureInfo.InvariantCulture));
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
                    // so this end waits out T3 and gets a SecsTimeoutException. Worth logging and
                    // not worth stopping over: the wafers keep coming either way.
                    logger.LogWarning("The host did not take the wafer map: {Reason}", exception.Message);
                }

                // And the lot leaving the chamber, which in stream 3 is a movement rather than a
                // status change: it has gone from one location to another, and a host tracking
                // where material is needs both numbers.
                try
                {
                    var taken = await material
                        .ReportMovementAsync(
                            new MaterialMovement
                            {
                                MaterialId = chamber.LotId,
                                Location = ProcessLocation,
                                Destination = UnloadLocation,
                            },
                            stoppingToken)
                        .ConfigureAwait(false);

                    logger.LogInformation("Reported {LotId} moving to the unload port (ACKC3: {Taken}).", chamber.LotId, taken);
                }
                catch (SecsException exception)
                {
                    logger.LogWarning("The host did not take the movement report: {Reason}", exception.Message);
                }
            }

            if (inventory is MaterialInMemorySource emptying)
            {
                emptying.Unload(chamber.LotId);
            }

            chamber.Stop();
        }
    }
}
