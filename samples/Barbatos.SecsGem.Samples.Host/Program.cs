// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Threading.Channels;
using Barbatos.SecsGem;
using Barbatos.SecsGem.Carriers;
using Barbatos.SecsGem.ControlJobs;
using Barbatos.SecsGem.ProcessDefinitions;
using Barbatos.SecsGem.ProcessJobs;
using Barbatos.SecsGem.Productivity;
using Barbatos.SecsGem.Catalog;
using Barbatos.SecsGem.ControlPrograms;
using Barbatos.SecsGem.DataSets;
using Barbatos.SecsGem.Gem;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.ItemTransfer;
using Barbatos.SecsGem.Material;
using Barbatos.SecsGem.MaterialFlow;
using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Recipes;
using Barbatos.SecsGem.Subsystems;
using Barbatos.SecsGem.PerformanceFlow;
using Barbatos.SecsGem.PerformanceTracking;
using Barbatos.SecsGem.Substrates;
using Barbatos.SecsGem.WaferMap;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Samples.Host;

/// <summary>
/// A host: active HSMS, selecting the equipment and driving a GEM conversation end to end.
/// </summary>
/// <remarks>
/// <para>Two ways to run it.</para>
/// <para>
/// With no arguments it runs <em>both</em> entities in one process over an in-memory transport -
/// a real host connection, a real equipment connection, a real <see cref="GemEquipment"/> and a
/// real <see cref="GemHost"/>, with real timers and real encoded frames and no port. That is the
/// version worth reading: the whole conversation is in one file and it either works or exits
/// non-zero.
/// </para>
/// <code>dotnet run --project samples/Barbatos.SecsGem.Samples.Host</code>
/// <para>With <c>--tcp</c> it connects to the equipment sample over a socket instead.</para>
/// <code>
/// dotnet run --project samples/Barbatos.SecsGem.Samples.Equipment
/// dotnet run --project samples/Barbatos.SecsGem.Samples.Host -- --tcp
/// </code>
/// <para>
/// Every message this host sends goes through <see cref="GemHost"/>, which is why there is no
/// table of hand-built bodies here any more and why nothing in this file compares an
/// acknowledgement byte against a literal.
/// </para>
/// </remarks>
internal static class Program
{
    private const uint ControlStateVariable = 1;
    private const uint PressureVariable = 2;
    private const uint LotIdVariable = 10;

    /// <summary>E10 availability, published the way a fab actually publishes it: as a status variable.</summary>
    /// <remarks>
    /// The point of the E10 section below. Neither E10 nor E79 defines a message, so the numbers
    /// reach a host as whatever the equipment already publishes - and a GEM status variable is
    /// what that is. Nothing in the productivity package knows this variable exists.
    /// </remarks>
    private const uint AvailabilityVariable = 3;
    private const uint ClockVariable = 4;
    private const uint SpoolCountVariable = 5;
    private const uint SpoolStartVariable = 6;
    private const uint RetryConstant = 101;
    private const uint TransmitConstant = 102;
    private const uint TimeFormatConstant = 103;
    private const uint ProcessEndEvent = 1_001;
    private const uint OfflineEvent = 3_000;
    private const uint LocalEvent = 3_001;
    private const uint RemoteEvent = 3_002;
    private const uint PressureLimitEvent = 2_500;
    private const uint HostReport = 6_000;

    private static readonly ConcurrentQueue<string> ErrorReports = new();
    private static readonly ConcurrentQueue<string> Reports = new();

    /// <summary>Stream 16's alerts, kept apart from the GEM ones.</summary>
    /// <remarks>
    /// Its own queue because the GEM queue is drained as the conversation goes, and an S16F7 that
    /// arrived while a handler was emptying it would be printed as a collection event. They are
    /// different things from different standards.
    /// </remarks>
    private static readonly ConcurrentQueue<string> ProcessReports = new();

    /// <summary>What this sample needs to walk E87, E90, E94 and E40, bundled into one parameter.</summary>
    /// <param name="Host">The host side of E87, which decides.</param>
    /// <param name="Machine">The carrier state machines, which in this mode are in the same process.</param>
    /// <param name="Substrates">The substrate tracker, which has no host side at all: E90 has no messages.</param>
    /// <param name="Jobs">The control jobs. One is created as an object, on stream 14.</param>
    /// <param name="JobHost">The host side of S16F27, the message that commands a control job.</param>
    /// <param name="Processes">The process jobs - E40, on stream 16.</param>
    /// <param name="ProcessHost">The host side of E40.</param>
    /// <param name="Bridge">The E87-E90 join, which turned the slot map into these substrates.</param>
    /// <param name="Performance">E116's modules, which account for where this machine's time went.</param>
    /// <param name="Clock">
    /// The clock those durations are measured on - the sample's own, because a demonstration that
    /// waited twenty real minutes to show twenty minutes of etching would not be a demonstration.
    /// It is the same seam a test uses, which is the point worth taking away.
    /// </param>
    /// <param name="Flow">The E116-E10 join, which turns those modules into a shift.</param>
    /// <param name="CarrierJobs">The E87-E94 join, which tells a lot that its boxes turned up.</param>
    /// <param name="LotJobs">The E94-E40 join, which runs the process jobs a lot lists.</param>
    /// <param name="LotWafers">The E94-E90 join, which sends the wafers where the host wants them.</param>
    private sealed record MaterialDemo(
        CarrierHost Host,
        CarrierManager Machine,
        SubstrateTracker Substrates,
        ControlJobManager Jobs,
        ControlJobHost JobHost,
        ProcessJobManager Processes,
        ProcessJobHost ProcessHost,
        CarrierSubstrateBridge Bridge,
        PerformanceTracker Performance,
        SampleClock Clock,
        PerformanceProductivityBridge Flow,
        ControlJobCarrierBridge CarrierJobs,
        ControlJobProcessBridge LotJobs,
        ControlJobSubstrateBridge LotWafers);

    /// <summary>The two ends of stream 8, which are the same type.</summary>
    /// <param name="Host">This process's end.</param>
    /// <param name="Machine">The other end, when it is in this process. Null over a socket.</param>
    private sealed record ProgramDemo(ControlProgramPeer Host, ControlProgramPeer? Machine);

    /// <summary>The type of item this host takes from a machine. The name is its own.</summary>
    private const string HostLogType = "SAMPLE:DAILYLOG";

    /// <summary>What the host has: nothing yet, and a place for a machine's logs.</summary>
    private static ItemInMemoryStore HostItems() => new(ItemType.Writable(HostLogType));

    /// <summary>The two ends of stream 21, which are the same type with another role.</summary>
    /// <param name="Host">This process's end.</param>
    /// <param name="Machine">The other end, when it is in this process. Null over a socket.</param>
    private sealed record ItemDemo(
        ItemTransferPeer Host,
        ItemTransferPeer? Machine);

    /// <summary>The two ends of stream 13, and the one that asks for tables.</summary>
    /// <param name="Host">This process's end, which has a store of its own for the machine to read from.</param>
    /// <param name="Tables">This process's end for the tables.</param>
    /// <param name="Machine">The other end, when it is in this process. Null over a socket.</param>
    private sealed record DataSetDemo(
        DataSetPeer Host,
        DataTablePeer Tables,
        DataSetPeer? Machine);

    /// <summary>What the host has for the machine to read: a program too large for one message.</summary>
    private static DataSetInMemoryStore HostDataSets()
    {
        var store = new DataSetInMemoryStore();

        store.Put(new DataSet
        {
            Name = "RECIPE-LONG",
            Kind = DataSetKind.ProcessProgram,
            Content = DataSetContent.From(new byte[200_000]),
        });

        // And a recipe of stream 15, which goes the same way under its specifier.
        store.Put(new DataSet { Name = "PROD>ETCH-LONG>", Content = DataSetContent.From(new byte[200_000]) });

        // And a container of stream 19 with two elements in it, one of which the machine will not have.
        store.Put(ElementLibrary.Pack(
            ContainerId,
            new ElementLibrary.Element(ElementLibrary.OxideUid, "ETCH-OXIDE", "recipe", "2026-12-26T08:00:00", ElementLibrary.PumpDownGroup, "STEP 1: etch 55s"),
            new ElementLibrary.Element(ElementLibrary.EtchUid, "ETCH-POLY", "recipe", "2026-12-26T08:00:00", string.Empty, "STEP 1: etch 41s")));

        return store;
    }

    /// <summary>The two ends of stream 15.</summary>
    /// <param name="Host">This process's end, which asks.</param>
    /// <param name="Machine">The other end, when it is in this process. Null over a socket.</param>
    private sealed record RecipeDemo(RecipePeer Host, RecipePeer? Machine);

    /// <summary>What the container is called that this host has for the machine.</summary>
    private const string ContainerId = "7A6B5C4D-3E2F-4101-9213-243546576879";

    /// <summary>A reader of carrier tags, for a machine that has one: this one makes up what they say.</summary>
    private sealed class SampleTags : ICarrierTagAccess
    {
        private string _data = "LOT-7;25;PRODUCT";

        public ValueTask<CarrierTagReadResult> ReadAsync(CarrierTagRequest request, CancellationToken cancellationToken)
            => ValueTask.FromResult(new CarrierTagReadResult
            {
                Result = new CarrierActionResult { Acknowledgement = CarrierAcknowledgement.Performed },
                Data = _data,
            });

        public ValueTask<CarrierActionResult> WriteAsync(
            CarrierTagRequest request,
            string data,
            CancellationToken cancellationToken)
        {
            _data = data;

            return ValueTask.FromResult(new CarrierActionResult { Acknowledgement = CarrierAcknowledgement.Performed });
        }
    }

    /// <summary>
    /// A clock the sample moves by hand.
    /// </summary>
    /// <remarks>
    /// Twelve lines, and it is the whole reason E116's figures in this sample are readable: every
    /// duration the performance tracker reports comes from a <see cref="TimeProvider"/>, so a
    /// sample can hand it one that jumps and a test can hand it <c>FakeTimeProvider</c>. Nothing
    /// in the package knows the difference.
    /// </remarks>
    private sealed class SampleClock(DateTimeOffset start) : TimeProvider
    {
        private long _stamp;

        /// <inheritdoc/>
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        /// <inheritdoc/>
        public override DateTimeOffset GetUtcNow() => start.AddTicks(_stamp);

        /// <inheritdoc/>
        public override long GetTimestamp() => _stamp;

        /// <summary>Moves the clock on.</summary>
        /// <param name="by">How far.</param>
        public void Advance(TimeSpan by) => _stamp += by.Ticks;
    }

    /// <summary>The carrier this sample walks through E87.</summary>
    private const string CarrierName = "CAR-001";

    /// <summary>A second carrier, the one that sits in the machine's buffer rather than on a port.</summary>
    private const string StoredCarrier = "CAR-009";

    /// <summary>The one place in that buffer, as a <c>LOCID</c>.</summary>
    private const string BufferLocation = "BUFFER-1";

    /// <summary>Where this machine processes a wafer, as E90 names the place.</summary>
    private const string ChuckLocation = "CHUCK";
    private const string LoadLockLocation = "LOADLOCK";

    /// <summary>The machine as a whole, as an E116 module.</summary>
    private const string MachineModule = "EQUIPMENT";

    /// <summary>The chamber that does the work, as an E116 module.</summary>
    /// <remarks>
    /// The same piece of hardware the stream 14 chamber object further up describes, seen from the
    /// other end: that one says what it is set to, this one says what it has been doing with its
    /// time.
    /// </remarks>
    private const string ChamberModule = "PM1";

    /// <summary>What a slot of the carrier is called as a substrate location.</summary>
    /// <param name="slot">The slot, counting from one.</param>
    /// <returns>Its location name.</returns>
    /// <remarks>
    /// E90 leaves the naming to the equipment, which is why this is a method in the sample rather
    /// than something the package decides: a fab that names its slots differently changes this and
    /// nothing else.
    /// </remarks>
    private static string SlotLocation(int slot, string carrier = CarrierName) => $"{carrier}-SLOT-{slot:00}";

    /// <summary>Twenty-five slots with two of them empty, one state each.</summary>
    /// <remarks>What the host says is in the carrier and what the machine then finds in it.</remarks>
    private static readonly CarrierSlotState[] SlotMap =
    [
        .. Enumerable.Range(1, 25).Select(static slot => slot is 13 or 24
            ? CarrierSlotState.Empty
            : CarrierSlotState.CorrectlyOccupied),
    ];

    /// <summary>The recipe this lot runs, as a <c>PPID</c>.</summary>
    /// <remarks>
    /// Named rather than written five times: the remote command below starts it, E94 carries it as
    /// the control job's processing specification, and E40 carries it as the process job's
    /// <c>PPID</c> - and a sample where those three disagreed would be demonstrating nothing.
    /// </remarks>
    private const string StartedProgram = "RECIPE-7";

    /// <summary>The wafer this sample takes all the way through.</summary>
    /// <remarks>
    /// Slot three of the carrier, which E90 tracks and E40 runs: a process job's material and a
    /// substrate are the same wafer seen by two standards, and correlating them is the
    /// application's business - this line is that correlation.
    /// </remarks>
    private const string Wafer = CarrierName + "-03";

    /// <summary>The process job the machine runs one wafer of this lot under.</summary>
    /// <remarks>
    /// A control job is the lot; a process job is one piece of work inside it. This sample runs one
    /// of each, which is the smallest arrangement that shows why they are two standards.
    /// </remarks>
    private const string ProcessJobName = "PJ-1";

    /// <summary>The control job the host queues for this carrier.</summary>
    /// <remarks>
    /// A host may name a job or leave the machine to; this one asks, because a sample that printed
    /// a generated name would not show that S14F10 carries the name back either way.
    /// </remarks>
    private const string JobName = "CJ-1";

    /// <summary>The chamber, as stream 14 names it.</summary>
    /// <summary>The second chamber, which is the reason E39's enhanced stream 2 exists.</summary>
    /// <remarks>
    /// The first one is <see cref="ChamberModule"/>, and it is deliberately the same constant the
    /// E116 modules use: one piece of hardware, addressed by three standards in this sample - as a
    /// stream 14 object with a setpoint, as an E116 module with an account of its time, and here
    /// as the owner of its own copy of a machine-wide status variable.
    /// </remarks>
    private const string SecondChamber = "PM2";

    private const string ChamberObject = "CH-1";

    /// <summary>And its type. Both are the machine's own vocabulary: E5 does not define object types.</summary>
    private const string ChamberType = "Chamber";

    /// <summary>The lot the remote command below starts, and so the wafer the map comes back for.</summary>
    /// <remarks>
    /// Named rather than written twice: in stream 12 the material identifier is how the map is
    /// addressed, and a host that asked for one lot and looked up another would find nothing and
    /// blame the equipment.
    /// </remarks>
    private const string StartedLot = "LOT-2026-1115";

    /// <summary>The program this host keeps for that lot, which no machine has until it asks.</summary>
    private const string HostProgram = "RECIPE-HOST";

    private static ReadOnlySpan<byte> HostProgramBody => "STEP 1: vent\nSTEP 2: unload\n"u8;

    /// <summary>Puts one program in what this host keeps, and says which lot it is for.</summary>
    private static async Task KeepProgramAsync(IGemProcessProgramStore programs, IGemProcessMatrix matrix)
    {
        await programs.SaveAsync(HostProgram, HostProgramBody.ToArray(), CancellationToken.None);
        await matrix.UpdateAsync([new(HostProgram, [StartedLot])], CancellationToken.None);
    }

    /// <summary>The loopback chamber's pressure, which the conversation moves to cross a band.</summary>
    private static double _pressure = 1_013.25d;

    /// <summary>The tool E10 is accounting for, so the status variable above can read it.</summary>
    private static ProductivityTracker? _productivity;

    private static async Task<int> Main(string[] args)
        => args.Contains("--tcp") ? await RunOverTcpAsync() : await RunInOneProcessAsync();

    // ------------------------------------------------------------------ in one process

    private static async Task<int> RunInOneProcessAsync()
    {
        Console.WriteLine("Barbatos.SecsGem - a host and GEM equipment in one process");
        Console.WriteLine("==========================================================");
        Console.WriteLine();

        var options = new SecsGemOptions
        {
            DeviceId = 7,
            LinkTestInterval = TimeSpan.FromSeconds(30),
        };

        var gemOptions = new GemOptions
        {
            ModelName = "BRBTOS-1",
            SoftwareRevision = "0.1.0",
            DefaultControlState = GemControlState.OnlineRemote,
        };

        var hostOptions = new GemHostOptions();

        // Two transports wired to each other. Both halves are real pipes, so each connection sees
        // the same segmented reads it would see on a socket.
        var (active, passive) = InMemorySecsTransport.CreatePair();

        // The cycle the registrations solve with a deferred factory, written out by hand twice
        // because this sample has no container: a router needs its handlers, the handlers need the
        // GEM object, and the GEM object needs the connection the router is being built for.
        GemEquipment? pendingEquipment = null;
        GemHost? pendingHost = null;

        var equipmentRoutes = new SecsMessageRouterBuilder();

        foreach (var (stream, function) in GemEquipment.HandledMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingEquipment!.HandleAsync(transaction, token));
        }

        // And both halves of stream 7, each a capability of its own - the conversation below sends
        // a structured recipe and then asks the questions that are not per-format. Equipment that
        // holds no recipes leaves both out and answers S9F3 for stream 7, which is the honest
        // answer.
        //
        // Three rows are about a program rather than about its form - the delete, the directory and
        // the question which forms it is held in - and have a list of their own, which goes with
        // either half. Checking a program and describing what the machine takes are two more.
        foreach (var (stream, function) in GemEquipment.ProcessProgramMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingEquipment!.HandleAsync(transaction, token));
        }

        foreach (var (stream, function) in GemEquipment.FormattedProcessProgramMessages
            .Concat(GemEquipment.SharedProcessProgramMessages)
            .Concat(GemEquipment.ProcessProgramVerificationMessages)
            .Concat(GemEquipment.ProcessCapabilitiesMessages))
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingEquipment!.HandleAsync(transaction, token));
        }

        // And the matrix, which says which program is for which material.
        foreach (var (stream, function) in GemEquipment.ProcessMatrixMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingEquipment!.HandleAsync(transaction, token));
        }

        // And terminal services, so the host below can put something in front of an operator.
        foreach (var (stream, function) in GemEquipment.TerminalMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingEquipment!.HandleAsync(transaction, token));
        }

        // Service programs and the spool, which between them declare the rest of stream 2. Both
        // are opt-in and both have to be registered here, or the host below is refused with S9F5 for
        // a function nobody declared.
        foreach (var (stream, function) in GemEquipment.ServiceProgramMessages.Concat(GemEquipment.SpoolMessages))
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingEquipment!.HandleAsync(transaction, token));
        }

        // And traces, data reports and limits, which need nothing registered with them.
        foreach (var (stream, function) in GemEquipment.TraceMessages
            .Concat(GemEquipment.DataReportMessages)
            .Concat(GemEquipment.LimitMessages))
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingEquipment!.HandleAsync(transaction, token));
        }

        // Wafer mapping, which runs the other way round: in stream 12 the equipment sends and the
        // host answers, so what the equipment declares is one message - the error report the host
        // may send it about a map.
        WaferMapEquipment? pendingMapper = null;
        WaferMapHost? pendingMapHost = null;

        foreach (var (stream, function) in WaferMapEquipment.HandledMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingMapper!.HandleAsync(transaction, token));
        }

        // And material status, which is the one stream here where both ends send: the machine
        // answers four primaries of the host's and sends four of its own.
        MaterialEquipment? pendingMaterial = null;
        MaterialHost? pendingMaterialHost = null;

        foreach (var (stream, function) in MaterialEquipment.HandledMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingMaterial!.HandleAsync(transaction, token));
        }

        // And stream 4's handoff, which is the one capability here with no host half and no
        // equipment half: it is between a sender and a receiver of material, and either may be
        // either. So the same nine primaries go on both routers, and the same type sits at both ends.
        MaterialHandoff? pendingSendingEnd = null;
        MaterialHandoff? pendingReceivingEnd = null;

        foreach (var (stream, function) in MaterialHandoff.HandledMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingReceivingEnd!.HandleAsync(transaction, token));
        }

        // The same goes for two machines that carry out a transfer job between them. The vehicle of
        // this demonstration sits on the host's end of the link; in a fab it has a link of its own.
        MaterialTransferPartner? pendingEtcher = null;

        foreach (var (stream, function) in MaterialTransferPartner.HandledMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingEtcher!.HandleAsync(transaction, token));
        }

        // And object services. The machine has the objects, so the machine declares the stream;
        // the host below only asks, which needs nothing declared at all.
        ObjectServices? pendingObjects = null;

        foreach (var (stream, function) in ObjectServices.HandledMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingObjects!.HandleAsync(transaction, token));
        }

        // And a command addressed to one object of the machine, which is one more primary on stream 2
        // beside GEM's own: both sets on one routing table with nothing lost.
        EnhancedServicesEquipment? pendingEnhanced = null;

        foreach (var (stream, function) in EnhancedServicesEquipment.HandledMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingEnhanced!.HandleAsync(transaction, token));
        }

        // And E87: six primaries on stream 3, with the carrier and load port attributes going out
        // through the object services above.
        CarrierEquipment? pendingCarriers = null;

        foreach (var (stream, function) in CarrierEquipment.HandledMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingCarriers!.HandleAsync(transaction, token));
        }

        // And E40 on stream 16, with a job's attributes going out through the same object services. One
        // more of that stream commands a control job, and needs nothing but the state machine.
        ProcessJobEquipment? pendingProcesses = null;

        foreach (var (stream, function) in ProcessJobEquipment.HandledMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingProcesses!.HandleAsync(transaction, token));
        }

        ControlJobEquipment? pendingControlJobs = null;

        foreach (var (stream, function) in ControlJobEquipment.HandledMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingControlJobs!.HandleAsync(transaction, token));
        }

        // The host's side of the same arrangement. S1F13, S1F1, S5F1, S6F11, S6F13 and stream 9 -
        // everything a machine may send a host unprompted.
        var hostRoutes = new SecsMessageRouterBuilder();

        foreach (var (stream, function) in GemHost.HandledMessages)
        {
            hostRoutes.OnPrimary(stream, function, (transaction, token) => pendingHost!.HandleAsync(transaction, token));
        }

        // And all ten primaries of stream 12, which is where the asymmetry shows: the host end of
        // wafer mapping answers nearly the whole stream, because the equipment is the one sending.
        // And stream 7 from the machine, for the programs this host keeps itself.
        foreach (var (stream, function) in GemHost.ProcessProgramMessages
            .Concat(GemHost.SharedProcessProgramMessages)
            .Concat(GemHost.ProcessMatrixMessages))
        {
            hostRoutes.OnPrimary(stream, function, (transaction, token) => pendingHost!.HandleAsync(transaction, token));
        }

        foreach (var (stream, function) in WaferMapHost.HandledMessages)
        {
            hostRoutes.OnPrimary(stream, function, (transaction, token) => pendingMapHost!.HandleAsync(transaction, token));
        }

        foreach (var (stream, function) in MaterialHost.HandledMessages)
        {
            hostRoutes.OnPrimary(stream, function, (transaction, token) => pendingMaterialHost!.HandleAsync(transaction, token));
        }

        // The other half of the handoff's registration, here because this is where the host's
        // router exists. Both ends declare the same nine primaries, which is the one list in this
        // stack that is both what a type sends and what it answers.
        foreach (var (stream, function) in MaterialHandoff.HandledMessages)
        {
            hostRoutes.OnPrimary(stream, function, (transaction, token) => pendingSendingEnd!.HandleAsync(transaction, token));
        }

        MaterialTransferPartner? pendingVehicle = null;

        foreach (var (stream, function) in MaterialTransferPartner.HandledMessages)
        {
            hostRoutes.OnPrimary(stream, function, (transaction, token) => pendingVehicle!.HandleAsync(transaction, token));
        }

        // And stream 4's job half, which is the opposite arrangement: these four pairs are
        // directional, so each end declares the *other* end's primaries. The machine answers the
        // create, the command and the inquire; the host answers the alert.
        MaterialTransferJobs? pendingMachineJobs = null;
        MaterialTransferJobs? pendingHostJobs = null;

        foreach (var (stream, function) in MaterialTransferJobs.EquipmentMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingMachineJobs!.HandleAsync(transaction, token));
        }

        foreach (var (stream, function) in MaterialTransferJobs.HostMessages)
        {
            hostRoutes.OnPrimary(stream, function, (transaction, token) => pendingHostJobs!.HandleAsync(transaction, token));
        }

        // Every message of stream 13 goes either way, and so do the eight of stream 7 that move a large
        // program as a data set.
        DataSetPeer? pendingMachineDataSets = null;
        DataSetPeer? pendingHostDataSets = null;
        DataTablePeer? pendingMachineTables = null;

        foreach (var (stream, function) in DataSetPeer.HandledMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingMachineDataSets!.HandleAsync(transaction, token));
            hostRoutes.OnPrimary(stream, function, (transaction, token) => pendingHostDataSets!.HandleAsync(transaction, token));
        }

        foreach (var (stream, function) in DataTablePeer.HandledMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingMachineTables!.HandleAsync(transaction, token));
        }

        // And stream 18, which goes the same way: a host asks a subsystem and never the reverse.
        SubsystemEquipment? pendingSubsystems = null;

        foreach (var (stream, function) in SubsystemEquipment.HandledMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingSubsystems!.HandleAsync(transaction, token));
        }

        // Stream 8 has two questions and either end may ask them, so the same two routes go into both
        // tables.
        ControlProgramPeer? pendingMachinePrograms = null;
        ControlProgramPeer? pendingHostPrograms = null;

        foreach (var (stream, function) in ControlProgramPeer.HandledMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingMachinePrograms!.HandleAsync(transaction, token));
            hostRoutes.OnPrimary(stream, function, (transaction, token) => pendingHostPrograms!.HandleAsync(transaction, token));
        }

        // And stream 21, nine of whose ten questions either end may ask. The machine answers the tenth as
        // well, which deletes, and only a host sends it.
        ItemTransferPeer? pendingMachineItems = null;
        ItemTransferPeer? pendingHostItems = null;

        foreach (var (stream, function) in ItemTransferPeer.HandledMessages(ItemTransferRole.Equipment))
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingMachineItems!.HandleAsync(transaction, token));
        }

        foreach (var (stream, function) in ItemTransferPeer.HandledMessages(ItemTransferRole.Host))
        {
            hostRoutes.OnPrimary(stream, function, (transaction, token) => pendingHostItems!.HandleAsync(transaction, token));
        }

        // And stream 15. The machine takes recipes and keeps no recipe namespace, and the host only asks. Three
        // messages go either way.
        RecipePeer? pendingMachineRecipes = null;
        RecipePeer? pendingHostRecipes = null;

        foreach (var (stream, function) in RecipePeer.HandledMessages.Concat(RecipePeer.ExecutorMessages))
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingMachineRecipes!.HandleAsync(transaction, token));
        }

        foreach (var (stream, function) in RecipePeer.HandledMessages)
        {
            hostRoutes.OnPrimary(stream, function, (transaction, token) => pendingHostRecipes!.HandleAsync(transaction, token));
        }

        // And stream 19. The machine has elements and does things with them, and the host hears what became of
        // the containers it sent.
        PdePeer? pendingMachineElements = null;
        PdePeer? pendingHostElements = null;

        foreach (var (stream, function) in PdePeer.HandledMessages.Concat(PdePeer.LibraryMessages).Concat(PdePeer.ExecutorMessages))
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) => pendingMachineElements!.HandleAsync(transaction, token));
        }

        foreach (var (stream, function) in PdePeer.HandledMessages)
        {
            hostRoutes.OnPrimary(stream, function, (transaction, token) => pendingHostElements!.HandleAsync(transaction, token));
        }

        // And two of stream 16: a job reached a milestone, and something happened to one.
        ProcessJobHost? pendingProcessHost = null;

        foreach (var (stream, function) in ProcessJobHost.HandledMessages)
        {
            hostRoutes.OnPrimary(stream, function, (transaction, token) => pendingProcessHost!.HandleAsync(transaction, token));
        }

        await using var equipmentLink = new HsmsConnection(options, passive, equipmentRoutes.Build());
        await using var hostLink = new HsmsConnection(options, active, hostRoutes.Build());
        await using var equipment = new GemEquipment(
            gemOptions,
            BuildModel(),
            equipmentLink,
            processPrograms: new GemInMemoryProcessProgramStore(),
            formattedProcessPrograms: new GemInMemoryFormattedProcessProgramStore(),
            terminal: new GemInMemoryTerminal(),
            spool: new GemInMemorySpool(),

            // A service program is one the host tells this machine to run, and then asks what it
            // produced. The run delegate is what makes it a service program at all - an in-memory
            // store cannot run anything, so it refuses by default.
            servicePrograms: new GemInMemoryServiceProgramStore
            {
                Run = (id, program) =>
                {
                    using var results = SecsItem.A($"{id}: {program.Length} bytes, exit 0");
                    return GemServiceProgramRun.Completed(results);
                },
            },
            processMatrix: new GemInMemoryProcessMatrix { Modes = [1] },

            // What this machine takes in a formatted recipe, and a check of recipes against it.
            processProgramVerifier: new GemCapabilityVerifier(RecipeCapabilities()),
            processCapabilities: RecipeCapabilities());
        // What S1F10 reports, a code for each port. Set here rather than beside the other delegates
        // further down, because the conversation reads stream 1 before it reaches them.
        equipment.AnswerMaterialTransferStatus =
            () => new GemMaterialTransferStatus(GemInputPortStatus.Preparing, GemOutputPortStatus.Idle);

        // The programs this host keeps, and which one is for which lot.
        var keptPrograms = new GemInMemoryProcessProgramStore();
        var hostMatrix = new GemInMemoryProcessMatrix();
        await KeepProgramAsync(keptPrograms, hostMatrix);

        await using var host = new GemHost(
            hostOptions,
            hostLink,
            processPrograms: keptPrograms,
            processMatrix: hostMatrix);

        // Neither end of stream 12 is disposable, and neither end of stream 3: no state, no timer,
        // nothing to release.
        var mapper = new WaferMapEquipment(equipmentLink);
        var maps = new WaferMapInMemoryStore();
        var mapHost = new WaferMapHost(maps, hostLink);

        // The machine is holding the lot the remote command below will start, at load port 1.
        var inventory = new MaterialInMemorySource();
        inventory.AddPort(portId: 1, location: 1);
        inventory.Load(location: 1, StartedLot, quantity: 25, timeToCompletion: 1_517);

        var materialEquipment = new MaterialEquipment(inventory, equipmentLink);
        var materialHost = new MaterialHost(hostLink);

        // One at each end of the same link. The machine end has something on port 2 and says so.
        var sendingEnd = new MaterialHandoff(hostLink);
        var receivingEnd = new MaterialHandoff(equipmentLink);
        var machineJobs = new MaterialTransferJobs(equipmentLink);
        var hostJobs = new MaterialTransferJobs(hostLink);

        var etcher = new MaterialTransferPartner(equipmentLink);
        var vehicle = new MaterialTransferPartner(hostLink);

        pendingEtcher = etcher;
        pendingVehicle = vehicle;
        pendingMachineJobs = machineJobs;
        pendingHostJobs = hostJobs;

        receivingEnd.AnswerOffer = (portId, _) => portId == 1
            ? MaterialSendAcknowledgement.Accepted
            : MaterialSendAcknowledgement.PortOccupied;

        // The machine has a log to be read, a record for each entry, and a table.
        var machineDataSets = new DataSetInMemoryStore();

        machineDataSets.Put(new DataSet
        {
            Name = "CHAMBER-LOG",
            Content = DataSetContent.FromRecords(["08:30 pump down", "08:41 23.9 degC, 4.1 mTorr", "08:55 vent"]),
        });

        var machineDataSetEnd = new DataSetPeer(equipmentLink, machineDataSets);
        var hostDataSetEnd = new DataSetPeer(hostLink, HostDataSets());
        var machineTableEnd = new DataTablePeer(equipmentLink, new SetpointTable());
        var hostTableEnd = new DataTablePeer(hostLink);

        // The machine's carrier ID reader, for stream 18: itself, and the head at its one port.
        var carrierReader = new SubsystemInMemoryService()
            .AddTarget("00", new SubsystemStatus("NE", "0", "IDLE", string.Empty))
            .AddTarget("01");

        carrierReader.SetId("01", "FOUP-0042");
        carrierReader.SetData("01", "LOT", "LOT-7   "u8.ToArray());
        carrierReader.SetAttribute("01", "HeadID", "01");
        carrierReader.SetAttribute("01", "HeadCondition", "NO");

        carrierReader.AnswerCommand = command =>
        {
            if (command.Name != SubsystemCommand.ChangeStateName)
            {
                return null;
            }

            var isMaintained = command.Parameters is [var state]
                && state.Format.IsText()
                && state.GetString() == SubsystemCommand.Maintenance;

            carrierReader.SetStatus(
                command.TargetId,
                new SubsystemStatus("NE", "0", isMaintained ? "MANT" : "IDLE", string.Empty));

            return SubsystemReply.Done();
        };

        var subsystemEquipment = new SubsystemEquipment(carrierReader);
        var subsystemHost = new SubsystemHost(hostLink);

        // What the machine runs, for the host to fetch, and the new boot program the host has for the
        // machine to fetch. A program is only ever given to somebody who asked for it.
        var machinePrograms = new ControlProgramPeer(
            equipmentLink,
            new ControlProgramSource
            {
                BootProgram = new byte[] { 0x7F, 0x45, 0x4C, 0x46, 0x02, 0x01 },
                ExecutiveProgram = "etcher 1.4.2"u8.ToArray(),
            });
        var hostPrograms = new ControlProgramPeer(
            hostLink,
            new ControlProgramSource { BootProgram = new byte[] { 0x7F, 0x45, 0x4C, 0x46, 0x02, 0x02 } });

        // Two item stores, because either end may ask the other what it has. A type nobody gave a store is
        // refused by it, and a read-only one is written by its own application alone.
        var machineItems = new ItemInMemoryStore(
            ItemType.Writable(ItemType.UnformattedProcessProgram),
            ItemType.ReadOnly(ItemType.GemDocumentation));

        machineItems.Put(new Item
        {
            Type = ItemType.UnformattedProcessProgram,
            Id = "RECIPE-7",
            Version = "2026122608300000",
            Content = ItemContent.FromText("STEP 1: pump down\nSTEP 2: etch 40s\n"),
        });
        machineItems.Put(new Item
        {
            Type = ItemType.GemDocumentation,
            Id = "gem-manual.txt",
            Content = ItemContent.FromText("This machine implements stream 21."),
        });

        var machineItemEnd = new ItemTransferPeer(ItemTransferRole.Equipment, equipmentLink, machineItems);
        var hostItemEnd = new ItemTransferPeer(ItemTransferRole.Host, hostLink, HostItems());

        // The machine's recipes, for stream 15. What makes one valid is the machine's to say, and this one wants
        // steps in it.
        using var recipeStore = new RecipeStore { Verifier = LargeRecipes.ChecksSteps };
        var largeRecipes = new LargeRecipes(recipeStore, machineDataSets, () => machineDataSetEnd, () => pendingMachineRecipes!);
        var machineRecipeEnd = new RecipePeer(equipmentLink, executor: recipeStore, large: largeRecipes);
        var hostRecipeEnd = new RecipePeer(hostLink);

        await recipeStore.DownloadAsync(
            new Recipe { Specification = "PROD>ETCH-7>", Body = RecipeBody.FromText("STEP 1: pump down\nSTEP 2: etch 40s\n") },
            mayOverwrite: false);

        // The machine's process definition elements, for stream 19.
        var machineElements = new ElementLibrary(machineDataSets, () => machineDataSetEnd);
        var machineElementEnd = new PdePeer(equipmentLink, machineElements, machineElements);
        var hostElementEnd = new PdePeer(hostLink);

        // The machine as objects: a chamber with two attributes and a load port with one. The
        // types and the attribute names are this machine's own - E5 does not define object types,
        // which is why no library can.
        var machineObjects = new ObjectInMemoryProvider();
        machineObjects.Add(new ObjectName(ChamberType, ChamberObject));
        machineObjects.Set(new ObjectName(ChamberType, ChamberObject), "Pressure", SecsItem.F8(1_013.25d));
        machineObjects.Set(new ObjectName(ChamberType, ChamberObject), "Setpoint", SecsItem.F8(1_013.25d));
        machineObjects.Add(new ObjectName("LoadPort", "PORT-1"));
        machineObjects.Set(new ObjectName("LoadPort", "PORT-1"), "State", SecsItem.A("ReadyToLoad"));

        // S2F49: a command with an object in front, for a machine with more than one of something.
        var chamberData = new EnhancedInMemoryProvider();

        // The command a host can address to one chamber. The control state is not checked here,
        // and this is the one line of the sample that says so out loud: this package cannot see
        // GEM's control state, so an equipment that performs work gates it itself, exactly as
        // GemRemoteCommand.RequiresRemoteControl does above.
        //
        // A refusal of a parameter names it: S2F50 carries one CEPACK per parameter refused, and
        // the host reads that list entry for entry, so a program this chamber does not hold is
        // reported against PPID rather than as a bare InvalidParameter.
        chamberData.SetCommand(
            SecondChamber,
            "PP-SELECT",
            request => request.Parameters.Count == 0
                ? EnhancedCommandResult.From(EnhancedCommandAcknowledgement.InvalidParameter)
                : request.Parameters.All(p => p.Name != "PPID" || p.Text == StartedProgram)
                    ? EnhancedCommandResult.From(EnhancedCommandAcknowledgement.CompletionLater)
                    : new EnhancedCommandResult
                    {
                        Acknowledgement = EnhancedCommandAcknowledgement.InvalidParameter,
                        Parameters =
                        [
                            new EnhancedParameterResult
                            {
                                Name = "PPID",
                                Acknowledgement = EnhancedParameterAcknowledgement.IllegalValue,
                            },
                        ],
                    });

        // E87's state machines, with one load port, in service and clear.
        var carrierManager = new CarrierManager();

        carrierManager.AddPort(1);
        carrierManager.SetServiceStatus(1, inService: true);

        // And one place in a buffer of its own, which is what lets a host ask it to move carriers in
        // and out. A machine without one refuses both.
        carrierManager.AddStorageLocation(BufferLocation);

        // E90's state machines. The slots are locations, and so is the chuck the wafers are
        // processed on: anything that holds one substrate at a time is a location.
        var substrateTracker = new SubstrateTracker();

        // Only the chuck: the twenty-five slot locations used to be declared here in a loop, and
        // the bridge below declares each one as it needs it.
        substrateTracker.AddLocation(ChuckLocation);

        // And a load lock, where a host may say that there is a wafer. A machine does not take that from a
        // host unless it says so.
        substrateTracker.AddLocation(LoadLockLocation);
        substrateTracker.AllowsHostRegistration = true;
        substrateTracker.AllowsHostUpdates = true;

        // It has a reader for what is scribed on a wafer. A lot from a carrier goes past it unread.
        substrateTracker.HasIdReader = true;

        // E94's state machine. Empty, because a control job is a host's instruction: this one
        // arrives as an S14F9 further down.
        var controlJobs = new ControlJobManager();

        // E40's state machine, with room for four jobs. Empty for the same reason E94's is: a
        // process job arrives as an S16F11.
        var processJobs = new ProcessJobManager { JobSpace = 4 };

        // A host may name the collection events that a job is to pause at. The machine's events are GEM's,
        // and the jobs are not, so this is where they meet.
        equipment.EventOccurred += (_, happened) =>
        {
            controlJobs.PauseOnEvent(happened.EventId);
            processJobs.PauseOnEvent(happened.EventId);
        };
        controlJobs.KnowsEvent = processJobs.KnowsEvent = equipment.Model.Events.ContainsKey;

        // E116's modules, on the sample's own clock. Two of them: the machine as a whole and the
        // chamber that does the work.
        var moduleClock = new SampleClock(new DateTimeOffset(2026, 3, 2, 6, 0, 0, TimeSpan.Zero));
        var performance = new PerformanceTracker(moduleClock);

        // E10 and E79 on the same clock, because they are the same day seen from further back:
        // E116 says what a chamber was doing this minute, E10 says what the tool was for the
        // shift. One tracker, because E10 measures a piece of equipment and this is one.
        _productivity = new ProductivityTracker(moduleClock);

        // And the join between them, on the module that is the tool. What the options hold is the
        // whole of what a fab has to say. E116 has a code for an interlock and none for a carrier
        // that is late, so that one goes by what the machine says beside the code.
        var performanceFlow = new PerformanceProductivityBridge(
            performance,
            _productivity,
            MachineModule,
            new PerformanceProductivityOptions
            {
                BlockedStates = { [PerformanceBlockedReason.SafetyThreshold] = EquipmentState.UnscheduledDowntime },
                BlockedStateOf = (_, text) =>
                    text.StartsWith("no material", StringComparison.Ordinal) ? EquipmentState.Standby : null,
                TaskStates = { [PerformanceTaskType.EquipmentMaintenance] = EquipmentState.ScheduledDowntime },
            });

        performanceFlow.Attach();

        performance.AddModule(MachineModule, new PerformanceModuleOptions { ElementType = PerformanceElementType.Equipment });
        performance.AddModule(ChamberModule);

        // One provider per connection, six things to answer for - carriers and load ports,
        // substrates and their locations, control jobs, process jobs, performance modules, and
        // this machine's own chamber. The composite is the library's, which is the whole point of
        // it existing: this sample used to carry its own.
        var equipmentObjects = new ObjectServices(
            equipmentLink,
            new CompositeObjectProvider(
                new CarrierObjectProvider(carrierManager),
                new SubstrateObjectProvider(substrateTracker),
                new ControlJobObjectProvider(controlJobs),
                new ProcessJobObjectProvider(processJobs),
                new PerformanceObjectProvider(performance),
                machineObjects));

        var hostObjects = new ObjectServices(hostLink);

        // The asking end of E39's enhanced stream 2. It declares nothing, because every primary in
        // that range travels host to equipment.
        var enhancedHost = new EnhancedServicesHost(hostLink);
        var carrierEquipment = new CarrierEquipment(carrierManager, new SampleTags());
        var carrierHost = new CarrierHost(hostLink);
        var processEquipment = new ProcessJobEquipment(processJobs, equipmentLink);
        var processHost = new ProcessJobHost(hostLink);

        // The E87-E90 join, which this sample used to write by hand: a verified slot map becomes
        // one substrate per occupied slot, named the way SlotLocation and the wafer names below
        // already named them. Attached, so nothing has to remember to call it.
        var bridge = new CarrierSubstrateBridge(
            carrierManager,
            substrateTracker,
            new CarrierSubstrateOptions
            {
                SlotLocationName = (carrier, slot) => SlotLocation(slot, carrier),
                SubstrateName = (carrier, slot) => $"{carrier}-{slot:00}",
            });

        bridge.Attach();

        // Where the wafers of a lot go when they are done, which the host says in the control job.
        var lotWafers = new ControlJobSubstrateBridge(carrierManager, controlJobs, substrateTracker, bridge);

        lotWafers.Attach();

        // And the other join in the same package: E40's endings reaching E90's wafers, so the
        // second job below - the one somebody stops part way - leaves a lot that adds up.
        var jobFlow = new ProcessJobSubstrateBridge(processJobs, substrateTracker);

        jobFlow.Attach();

        // And the third, between E87 and E94: a control job finding out that the carriers it
        // named have turned up. The two defaults left alone are the two that matter - every
        // identifier a job names is taken for a carrier, so material that has not arrived holds
        // the lot up, and a stopped carrier does not quietly complete it.
        var carrierJobs = new ControlJobCarrierBridge(carrierManager, controlJobs);

        carrierJobs.Attach();

        carrierJobs.Readied += (_, args) => Console.WriteLine(
            $"   [cj] {args.Result.ControlJobId}: {args.Result.Count} carrier(s) in"
            + (args.Result.IsAccepted ? " -> the lot may run" : $" and the job says no ({args.Result.Reason})"));

        carrierJobs.Stalled += (_, args) => Console.WriteLine(
            $"   [cj] {args.Result.ControlJobId} will not finish by itself: {args.Result.Reason}");

        // The lines E40 wants and no library can write for you: a state change becomes an S16F7, sent off
        // the manager's lock and one after another, because a host that heard Processing before Setup
        // would be told a story that did not happen. The equipment knows which changes are milestones
        // and says nothing for the others.
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var changes = Channel.CreateUnbounded<ProcessJobStateChangedEventArgs>();

        processJobs.JobStateChanged += (_, args) => changes.Writer.TryWrite(args);

        _ = Task.Run(async () =>
        {
            await foreach (var change in changes.Reader.ReadAllAsync(cts.Token).ConfigureAwait(false))
            {
                try
                {
                    await processEquipment.AlertAsync(change, cts.Token).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    Console.WriteLine($"   [equipment] S16F7 for {change.Job.ProcessJobId} did not get through: {exception.Message}");
                }
            }
        });

        processHost.Alerted += (_, alert) => ProcessReports.Enqueue(
            $"S16F7  <- {alert.ProcessJobId} reached {alert.Milestone} at {alert.At:HH:mm:ss}"
            + (alert.IsSuccessful ? string.Empty : $": {string.Join(", ", alert.Errors)}"));

        // E116's two events, printed rather than published: a CEID belongs to the equipment that
        // defines it, so this is the few lines an application with a GEM layer writes instead.
        performance.StateChanged += (_, args) => Console.WriteLine(
            $"   [ept] {args.Module.ModuleId} {args.Previous} -> {args.Current}"
            + (args.Module.BlockedReason is { } why ? $" ({why.Code}: {why.Text})" : string.Empty)
            + (args.Module.CurrentTask is { } task ? $" [{task.Name}]" : string.Empty));

        performance.TaskEnded += (_, args) => Console.WriteLine(
            $"   [ept] {args.Task.Name} on {args.Module.ModuleId} took {args.Elapsed}, {args.Blocked} of it blocked"
            + (args.Completed ? string.Empty : " - abandoned"));

        pendingEquipment = equipment;
        pendingHost = host;
        pendingMapper = mapper;
        pendingMapHost = mapHost;
        pendingMaterial = materialEquipment;
        pendingMaterialHost = materialHost;
        pendingSendingEnd = sendingEnd;
        pendingMachineDataSets = machineDataSetEnd;
        pendingHostDataSets = hostDataSetEnd;
        pendingMachineTables = machineTableEnd;
        pendingSubsystems = subsystemEquipment;
        pendingMachinePrograms = machinePrograms;
        pendingHostPrograms = hostPrograms;
        pendingMachineItems = machineItemEnd;
        pendingHostItems = hostItemEnd;
        pendingMachineRecipes = machineRecipeEnd;
        pendingHostRecipes = hostRecipeEnd;
        pendingMachineElements = machineElementEnd;
        pendingHostElements = hostElementEnd;
        pendingReceivingEnd = receivingEnd;
        pendingObjects = equipmentObjects;
        pendingEnhanced = new EnhancedServicesEquipment(chamberData);
        pendingCarriers = carrierEquipment;
        pendingProcesses = processEquipment;

        // Every S16F27 goes through the fourth join, so that a stop reaches the process jobs. It listens to
        // them only for the lot that shows it.
        var lotJobs = new ControlJobProcessBridge(processJobs, controlJobs);

        pendingControlJobs = new ControlJobEquipment(controlJobs)
        {
            PerformCommand = (controlJobId, command, action) =>
            {
                var result = lotJobs.Command(controlJobId, command, action);

                return new ControlJobResult { IsAccepted = result.IsAccepted, Error = result.Error };
            },
        };
        pendingProcessHost = processHost;

        Subscribe(host);

        equipmentLink.StateChanged += (_, state) => Console.WriteLine($"   [equipment link] {state}");
        hostLink.StateChanged += (_, state) => Console.WriteLine($"   [host link]      {state}");
        equipment.CommunicationStateChanged += (_, state) => Console.WriteLine($"   [equipment comms]   {state}");
        equipment.ControlStateChanged += (_, state) => Console.WriteLine($"   [equipment control] {state}");
        host.CommunicationStateChanged += (_, state) => Console.WriteLine($"   [host comms]        {state}");

        var running = Task.WhenAll(
            hostLink.RunAsync(cts.Token),
            equipmentLink.RunAsync(cts.Token),
            equipment.RunAsync(cts.Token));

        try
        {
            await WaitUntilAsync(() => hostLink.IsSelected && equipmentLink.IsSelected, "both ends to be selected");

            // The equipment sends its own S1F13 as soon as the link is selected; the host answers
            // it from its routing table. This is the moment a selected link becomes a GEM
            // conversation, and nothing may be reported before it.
            await WaitUntilAsync(() => equipment.IsCommunicating, "the equipment to establish communications");

            var ok = await ConversationAsync(
                host,
                hostLink,
                equipment,
                mapper,
                mapHost,
                materialEquipment,
                materialHost,
                sendingEnd,
                receivingEnd,
                machineJobs,
                hostJobs,
                etcher,
                vehicle,
                new DataSetDemo(hostDataSetEnd, hostTableEnd, machineDataSetEnd),
                subsystemHost,
                new ProgramDemo(hostPrograms, machinePrograms),
                new ItemDemo(hostItemEnd, machineItemEnd),
                new RecipeDemo(hostRecipeEnd, machineRecipeEnd),
                hostElementEnd,
                hostObjects,
                enhancedHost,
                new MaterialDemo(
                    carrierHost,
                    carrierManager,
                    substrateTracker,
                    controlJobs,
                    new ControlJobHost(hostLink),
                    processJobs,
                    processHost,
                    bridge,
                    performance,
                    moduleClock,
                    performanceFlow,
                    carrierJobs,
                    lotJobs,
                    lotWafers),
                cts.Token);

            // The operator's switch, and only here because it is at the machine's end. Going on-line is
            // a question: the machine sends S1F1, and a host that is not ready answers S1F0.
            Console.WriteLine();
            Console.WriteLine("-- the operator's switch --");
            Console.WriteLine();

            var ready = false;
            host.OnlineRequested += (_, request) => request.IsAllowed = Volatile.Read(ref ready);

            equipment.GoOffline();
            var refused = await equipment.GoOnlineAsync(cancellationToken: cts.Token);
            Console.WriteLine($"   S1F1  <- refused, and the machine is in {equipment.ControlState}");
            ok &= !refused && equipment.ControlState is GemControlState.HostOffline;

            // There the next word is the host's: S1F17. The operator asks again by going off first.
            Volatile.Write(ref ready, true);
            equipment.GoOffline();
            var allowed = await equipment.GoOnlineAsync(cancellationToken: cts.Token);
            Console.WriteLine($"   S1F1  <- allowed, and the machine is in {equipment.ControlState}");
            ok &= allowed && equipment.IsOnlineRemote;

            Console.WriteLine();
            Console.WriteLine("-- decode paths --");
            Console.WriteLine();
            Console.WriteLine($"   host      : {hostLink.FastPathFrames} fast, {hostLink.SlowPathFrames} slow");
            Console.WriteLine($"   equipment : {equipmentLink.FastPathFrames} fast, {equipmentLink.SlowPathFrames} slow");
            Console.WriteLine();
            Console.WriteLine(ok ? "OK" : "UNEXPECTED");

            return ok ? 0 : 1;
        }
        finally
        {
            await cts.CancelAsync();
            await Quietly(running);
        }
    }

    /// <summary>What the loopback equipment publishes.</summary>
    private static GemEquipmentModel BuildModel()
        => new GemEquipmentModelBuilder()
            .AddStandardVariable(ControlStateVariable, GemStandardVariable.ControlState)
            .AddStandardVariable(ClockVariable, GemStandardVariable.Clock)
            .AddStandardVariable(SpoolCountVariable, GemStandardVariable.SpoolCountActual)
            .AddStandardVariable(SpoolStartVariable, GemStandardVariable.SpoolStartTime)
            .AddControlStateEvents(OfflineEvent, LocalEvent, RemoteEvent)
            .AddSpoolEvents(3_100, 3_101, 3_102)
            .AddMessageRecognitionEvent(3_200)
            .AddStandardConstant(RetryConstant, GemStandardConstant.EstablishCommunicationsTimeout)
            .AddStandardConstant(TransmitConstant, GemStandardConstant.MaxSpoolTransmit)
            .AddStandardConstant(TimeFormatConstant, GemStandardConstant.TimeFormat)

            // The limit event is the machine's to name, because S2F45 carries no CEID: a host sets
            // the limit it cares about and the equipment says what it calls crossing it.
            .AddStatusVariable(
                PressureVariable,
                "Pressure",
                () => SecsItem.F8(Volatile.Read(ref _pressure)),
                "mbar",
                PressureLimitEvent)
            .AddDataVariable(LotIdVariable, "LotId", () => SecsItem.A("LOT-2026-1115"))

            // E10's availability as an ordinary status variable, which is the whole answer to
            // "where do these numbers go": neither E10 nor E79 has a message, so they go wherever
            // the equipment already publishes things. The read delegate is three lines and the
            // productivity package knows nothing about it.
            .AddStatusVariable(
                AvailabilityVariable,
                "Availability",
                () => SecsItem.F8(_productivity?.Report().AvailabilityEfficiency ?? 0d),
                "ratio")
            // What each event is about, which is S1F24's answer and not the same thing as the
            // reports a host links to it with S2F35. The machine describes its own events; the
            // host chooses what it wants told. Relink the event and this list does not move.
            // What an SFCD selects. A form is the machine's own, where a report is the host's: no
            // S2F33 defines one and a re-establish does not clear it.
            .AddStatusForm(1, ControlStateVariable, PressureVariable)
            .AddEvent(ProcessEndEvent, "ProcessEnd", [PressureVariable, LotIdVariable])
            .AddEvent(PressureLimitEvent, "PressureLimitCrossed", [PressureVariable])
            .AddRemoteCommand("START", (context, _) =>
            {
                var lot = context.GetText("LOTID");

                return ValueTask.FromResult(string.IsNullOrWhiteSpace(lot)
                    ? GemHostCommandAcknowledgement.InvalidParameter
                    : GemHostCommandAcknowledgement.CompletionLater);
            })

            // What reset 1 means here, as the equipment sample declares it too: the code is the
            // machine's own, so both halves of this sample have to agree on it.
            .AddReset(new GemReset
            {
                Code = 1,
                Handler = (_, _) => ValueTask.FromResult(GemResetAcknowledgement.Ok),
            })
            .Build();

    // ------------------------------------------------------------------ over a socket

    private static async Task<int> RunOverTcpAsync()
    {
        Console.WriteLine("Barbatos.SecsGem - host (active) connecting to 127.0.0.1:5000, device 7");
        Console.WriteLine();

        var services = new ServiceCollection();

        services.AddLogging(logging => logging.AddSimpleConsole(console =>
        {
            console.SingleLine = true;
            console.TimestampFormat = "HH:mm:ss.fff ";
        }));

        services
            .AddSecsGem(configuration: null, options =>
            {
                options.DeviceId = 7;
                options.Mode = HsmsConnectionMode.Active;
                options.IpAddress = "127.0.0.1";
                options.Port = 5000;
                options.LinkTestInterval = TimeSpan.FromSeconds(15);
            })
            .UseTcp()

            // One call in place of the five OnPrimary lines this used to need, and it declares
            // stream 9 as well - which the hand-written version did not, so an S9F7 from the
            // machine used to be answered with an S9F5 about the S9F7.
            .AddGemHost()

            // The programs this host keeps, and which one is for which lot. Without these two a machine
            // that asks is told S9F5.
            .AddGemHostProcessPrograms()
            .AddGemHostProcessMatrix()

            // So a prober on the other end of the socket gets an answer in stream 12. This mode
            // cannot drive that exchange - the equipment is the active party there, and it is in
            // another process - but it can answer it.
            .AddWaferMapHost()

            // And stream 13. A host has data sets of its own, because it sends one by having the machine open
            // it. It only asks for tables, so that half declares no message.
            .AddDataSets(HostDataSets())
            .AddDataTables()

            // And the end of stream 18 that asks. Nothing in that stream comes to a host unasked, so this
            // declares no message.
            .AddSubsystemHost()

            // And stream 8, which declares the same two messages at either end. This host has no
            // program to give, and says so when it is asked.
            .AddControlPrograms()

            // And stream 21. This is the end that may delete, and it has a store like the other: the
            // machine may ask what the host has, or send it a log.
            .AddItemTransferHost(HostItems())

            // And stream 15. This end has no recipe namespace of its own, so it asks and is told.
            .AddRecipes()

            // And stream 19. It has no elements of its own, and hears what became of those it sent.
            .AddProcessDefinitions()

            // And the four primaries a machine sends about its material. The four in the other
            // direction are this end sending, which needs nothing declared.
            .AddMaterialHost()

            // And object services for an end that only asks: no provider, so nothing is declared
            // and a prober asking this host about its objects gets an honest S9F5.
            .AddObjectServices();

        await using var provider = services.BuildServiceProvider();
        var link = provider.GetRequiredService<HsmsConnection>();
        var host = provider.GetRequiredService<GemHost>();

        Subscribe(host);
        await KeepProgramAsync(
            provider.GetRequiredService<IGemProcessProgramStore>(),
            provider.GetRequiredService<IGemProcessMatrix>());

        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var running = link.RunAsync(cts.Token);

        try
        {
            await WaitUntilAsync(() => link.IsSelected, "the equipment to select");

            var ok = await ConversationAsync(
                host,
                link,
                equipment: null,
                mapper: null,
                mapHost: null,
                materialEquipment: null,
                materialHost: null,
                sendingEnd: null,
                receivingEnd: null,
                machineJobs: null,
                hostJobs: null,
                etcher: null,
                vehicle: null,

                // Over a socket the machine's end is in the other process, so nobody makes it offer one.
                dataSets: new DataSetDemo(
                    provider.GetRequiredService<DataSetPeer>(),
                    provider.GetRequiredService<DataTablePeer>(),
                    null),

                subsystems: provider.GetRequiredService<SubsystemHost>(),

                // Over a socket the machine's end of stream 8 is in the other process, so this host
                // asks and nobody makes the machine ask back.
                controlPrograms: new ProgramDemo(provider.GetRequiredService<ControlProgramPeer>(), null),

                // Over a socket the machine's end is in the other process, and nobody makes it ask.
                items: new ItemDemo(provider.GetRequiredService<ItemTransferPeer>(), null),

                // The machine's end is in the other process.
                recipes: new RecipeDemo(provider.GetRequiredService<RecipePeer>(), null),
                elements: provider.GetRequiredService<PdePeer>(),
                objects: provider.GetRequiredService<ObjectServices>(),

                // Over a socket the equipment is the other sample, which does not serve E39's
                // enhanced stream 2 - so the host does not ask it.
                enhanced: null,
                flow: null,
                cts.Token);

            // And then wait for the prober to send a map, which is the half of stream 12 this mode
            // can take part in. The equipment sample sends one when a lot finishes. The lot started
            // earlier was abandoned by the S2F19 above, which is what a reset means on that machine,
            // so the host starts it again, and the machine takes a tick or two to run it.
            var maps = (WaferMapInMemoryStore)provider.GetRequiredService<IWaferMapStore>();

            Console.WriteLine();
            Console.WriteLine("-- and waits for the prober to map the wafer it was given --");
            Console.WriteLine();

            // The machine asks this host for the lot's program before it runs it, and keeps it. It may
            // still have it from an earlier run of this sample, so it is taken away first.
            await host.DeleteProcessProgramsAsync([HostProgram], cts.Token);

            var again = await provider.GetRequiredService<GemHost>()
                .SendHostCommandAsync("START", [("LOTID", StartedLot)], cts.Token);

            Console.WriteLine($"   S2F41 -> HCACK={again}");
            ok &= again.IsAccepted;

            await WaitUntilAsync(() => maps.Count > 0, "a wafer map to arrive from the equipment");

            var arrived = await maps.LoadRowDataAsync(new WaferMapDataRequest { MaterialId = StartedLot }, cts.Token);

            Console.WriteLine($"   S12F7 <- {arrived?.Rows.Count ?? 0} row(s) for {StartedLot}");
            ok &= arrived is not null && arrived.Rows.Count > 0;

            var asked = await host.RequestProcessProgramAsync(HostProgram, cts.Token);

            // The map may be the first start's, when the machine got to it before the reset did, and
            // then this lot has not run yet.
            for (var attempt = 0; asked is null && attempt < 100; attempt++)
            {
                await Task.Delay(100, cts.Token);
                asked = await host.RequestProcessProgramAsync(HostProgram, cts.Token);
            }

            Console.WriteLine($"   S7F5  -> {HostProgram}, {asked?.Length ?? 0} byte(s), which the machine had asked this host for");
            ok &= asked?.Span.SequenceEqual(HostProgramBody) == true;

            Console.WriteLine();
            Console.WriteLine($"   host: {link.FastPathFrames} fast, {link.SlowPathFrames} slow");
            Console.WriteLine(ok ? "OK" : "UNEXPECTED");

            return ok ? 0 : 1;
        }
        finally
        {
            await cts.CancelAsync();
            await Quietly(running);
        }
    }

    // ------------------------------------------------------------------ the conversation

    /// <summary>Establish, identify, read, configure reporting, command, send a recipe, and ask for something absent.</summary>
    /// <param name="host">The GEM host. Everything this conversation sends goes through it.</param>
    /// <param name="link">
    /// The connection underneath. Needed for the one message at the end that <see cref="GemHost"/>
    /// has no method for, which is the point of that part.
    /// </param>
    /// <param name="equipment">The loopback equipment, or null when talking to another process.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether every answer was the one expected.</returns>
    private static async Task<bool> ConversationAsync(
        GemHost host,
        HsmsConnection link,
        GemEquipment? equipment,
        WaferMapEquipment? mapper,
        WaferMapHost? mapHost,
        MaterialEquipment? materialEquipment,
        MaterialHost? materialHost,
        MaterialHandoff? sendingEnd,
        MaterialHandoff? receivingEnd,
        MaterialTransferJobs? machineJobs,
        MaterialTransferJobs? hostJobs,
        MaterialTransferPartner? etcher,
        MaterialTransferPartner? vehicle,
        DataSetDemo? dataSets,
        SubsystemHost? subsystems,
        ProgramDemo? controlPrograms,
        ItemDemo? items,
        RecipeDemo? recipes,
        PdePeer? elements,
        ObjectServices? objects,
        EnhancedServicesHost? enhanced,
        MaterialDemo? flow,
        CancellationToken cancellationToken)
    {
        var ok = true;

        Console.WriteLine();
        Console.WriteLine("-- the host opens the conversation --");
        Console.WriteLine();

        // S1F13 from this side too. The equipment has already established from its end, so this is
        // the second half of a handshake that E30 lets either side start.
        var commack = await host.EstablishCommunicationsAsync(cancellationToken);
        Console.WriteLine($"   S1F13 -> COMMACK={commack}");
        ok &= commack == GemCommunicationAcknowledgement.Accepted;

        // What there is to have, and since when by the machine's own clock.
        using (var spool = await host.ReadStatusAsync([SpoolCountVariable, SpoolStartVariable, ClockVariable], cancellationToken))
        {
            Console.WriteLine(
                $"   S1F3  -> {spool.Item![0].FirstValueOrDefault<uint>()} message(s) held, spool start \"{spool.Item[1].GetString()}\", clock {spool.Item[2].GetString()}");
            ok &= spool.Item.Count == 3 && spool.Item[2].GetString().Length == 16;
        }

        // How the machine is to behave towards this host: ask again after twenty seconds, and hand over
        // at most five hundred messages for one S6F23, with every time in the form that names its zone.
        // All of it is taken, or none.
        var constants = await host.WriteConstantsAsync(
            [(RetryConstant, SecsItem.U2(20)), (TransmitConstant, SecsItem.U4(500)), (TimeFormatConstant, SecsItem.U1((byte)SecsTimeFormat.Extended))],
            cancellationToken);

        using (var inForce = await host.ReadConstantsAsync([RetryConstant, TransmitConstant], cancellationToken))
        {
            Console.WriteLine($"   S2F15 -> EAC={constants}, now {inForce.Item![0].FirstValueOrDefault<ushort>()} s and {inForce.Item[1].FirstValueOrDefault<uint>()} message(s)");
            ok &= constants == GemEquipmentConstantAcknowledgement.Accepted
                && inForce.Item[0].FirstValueOrDefault<ushort>() == 20
                && inForce.Item[1].FirstValueOrDefault<uint>() == 500;
        }

        using (var clock = await host.ReadStatusAsync([ClockVariable], cancellationToken))
        {
            Console.WriteLine($"   S1F3  -> clock {clock.Item![0].GetString()}");
            ok &= SecsTime.TryParse(clock.Item[0].GetString(), out _) && clock.Item[0].GetString().EndsWith('Z');
        }

        // The first thing to ask a machine that may have been alone for a while. What it held comes in
        // the order it happened, and everything new waits behind it until this has been sent.
        var history = await host.RequestSpooledDataAsync(GemSpooledDataRequest.Transmit, cancellationToken);
        Console.WriteLine($"   S6F23 -> RSDA={history}");
        ok &= history is GemSpooledDataAcknowledgement.Accepted or GemSpooledDataAcknowledgement.NothingSpooled;

        // Null is not a failure: E30 has off-line equipment answer S1F1 with S1F0 rather than its
        // identity, which is how a host learns the machine is alive but not available without asking
        // a second question.
        var identity = await host.AreYouThereAsync(cancellationToken);
        Console.WriteLine($"   S1F1  -> {identity?.ToString() ?? "S1F0: the machine is off-line"}");
        ok &= identity is not null;

        // A question the machine does not do. It reports the stream and answers nothing, and the wait
        // ends there and not when T3 does.
        using (var unknown = new SecsMessage(77, 1, replyExpected: true) { Name = "Nobody's" })
        {
            try
            {
                using var answer = await link.SendAsync(unknown, cancellationToken);
                Console.WriteLine($"   S77F1 -> {answer}");
                ok = false;
            }
            catch (SecsRefusedException refused)
            {
                Console.WriteLine($"   S77F1 -> {refused.Refusal}: {refused.Message}");
                ok &= refused.Refusal is SecsRefusal.UnrecognizedStream;
            }
        }

        using (var status = await host.ReadStatusAsync([ControlStateVariable, PressureVariable], cancellationToken))
        {
            // One of the four replies whose body only the equipment knows the shape of, so it
            // arrives as the message and this sample disposes it. Position two is the second thing
            // asked for, because E5 answers an unknown identifier with a zero-length item in its
            // place rather than by leaving it out.
            var state = status.Item![0].FirstValueOrDefault<byte>();
            var pressure = status.Item[1].FirstValueOrDefault<double>();

            Console.WriteLine($"   S1F3  -> CONTROLSTATE={state}, PRESSURE={pressure:F2}");
            ok &= status.Item.Count == 2;
        }

        // And a namelist, which has a shape E5 pins down - so it arrives decoded, and an
        // identifier the machine does not have says so rather than coming back as a blank.
        var namelist = await host.ReadStatusNamelistAsync([PressureVariable, 999], cancellationToken);
        Console.WriteLine($"   S1F11 -> {string.Join("; ", namelist.Select(v => v.Exists ? v.ToString() : $"{v.Id} is not one of mine"))}");
        ok &= namelist.Count == 2;

        // S1F21 is S1F11's sibling and answers a different question: data variables, not status
        // ones. Asking it about PressureVariable - a status variable - gets the same "not one of
        // mine" a made-up identifier gets, which is the whole point of the two lists being two.
        var data = await host.ReadDataVariableNamelistAsync([LotIdVariable, PressureVariable], cancellationToken);
        Console.WriteLine($"   S1F21 -> {string.Join("; ", data.Select(v => v.Exists ? v.ToString() : $"{v.Id} is not a data variable"))}");
        ok &= data.Count == 2 && data[0].Exists && !data[1].Exists;

        // Status in one of the machine's own forms. SFCD has no table, so which form code 1 means
        // is the machine's to document - this library carries the byte and nothing more.
        using (var form = await host.ReadFormattedStatusAsync(1, cancellationToken))
        {
            Console.WriteLine($"   S1F5  -> form 1 carries {form.Item!.Count} value(s)");
            ok &= form.Item.Count == 2;
        }

        // Its twin, with the names beside the values, for a host that does not know the form.
        using (var named = await host.ReadFixedFormAsync(1, cancellationToken))
        {
            Console.WriteLine($"   S1F7  -> {named.Item![0][0].GetString()}, {named.Item[1][0].GetString()}");
            ok &= named.Item.Count == 2;
        }

        // A form nobody declared is the zero-length list those rows use as a refusal: neither
        // carries an acknowledgement code.
        using (var missing = await host.ReadFormattedStatusAsync(200, cancellationToken))
        {
            Console.WriteLine($"   S1F5  -> form 200 is not one of mine: {missing.Item!.Count} value(s)");
            ok &= missing.Item.Count == 0;
        }

        // And what the machine's two material ports are doing. In memory the machine answers from a
        // delegate this sample sets; over a socket the equipment sample sets its own.
        var transfer = await host.RequestMaterialTransferStatusAsync(cancellationToken);

        Console.WriteLine($"   S1F9  -> {transfer}");
        ok &= transfer is { InputPort: GemInputPortStatus.Preparing, OutputPort: GemOutputPortStatus.Idle };

        // And S1F23 asks what collection events there are and what each one is about. The variable
        // list is the machine's description, declared beside the event in the model.
        var events = await host.ReadCollectionEventNamelistAsync([], cancellationToken);
        Console.WriteLine($"   S1F23 -> {string.Join("; ", events.Select(e => $"{e.Name} about [{string.Join(", ", e.VariableIds)}]"))}");

        // Asserted against the one event this host knows by name rather than against a count -
        // the two machines this sample talks to declare different numbers of them, and a count
        // was the first version of this line and the reason the socket run failed.
        var processEnd = events.SingleOrDefault(e => e.Id == ProcessEndEvent);
        ok &= processEnd is { Exists: true } && processEnd.VariableIds.Contains(PressureVariable);

        Console.WriteLine();
        Console.WriteLine("-- and configures its own reporting --");
        Console.WriteLine();

        // The host defines the report it wants rather than taking whatever the equipment happens to
        // offer. This is the part of GEM that makes equipment usable by a host nobody wrote it for.
        var drack = await host.DefineReportsAsync([(HostReport, [PressureVariable, LotIdVariable])], cancellationToken);
        Console.WriteLine($"   S2F33 -> DRACK={drack}");
        ok &= drack == GemDefineReportAcknowledgement.Accepted;

        var lrack = await host.LinkEventsAsync([(ProcessEndEvent, [HostReport])], cancellationToken);
        Console.WriteLine($"   S2F35 -> LRACK={lrack}");
        ok &= lrack == GemLinkReportAcknowledgement.Accepted;

        var erack = await host.EnableEventsAsync(true, [ProcessEndEvent], cancellationToken);
        Console.WriteLine($"   S2F37 -> ERACK={erack}");
        ok &= erack == GemEnableEventAcknowledgement.Accepted;

        // And reads all three back, which is what a host does after a restart: S2F53, S2F55 and
        // S2F57 change nothing, where sending the definitions again would.
        foreach (var definition in await host.ReadReportDefinitionsAsync([HostReport, 9_999], cancellationToken))
        {
            Console.WriteLine($"   S2F53 -> {definition}");
            ok &= definition.Exists == (definition.Id == HostReport);
        }

        var links = await host.ReadEventLinksAsync([ProcessEndEvent], cancellationToken);
        var enabled = await host.ReadEnabledEventsAsync(cancellationToken);

        Console.WriteLine($"   S2F55 -> {links[0]}");
        Console.WriteLine($"   S2F57 -> enabled: {string.Join(", ", enabled)}");
        ok &= links[0].ReportIds is [HostReport] && enabled.Contains(ProcessEndEvent);

        Console.WriteLine();
        Console.WriteLine("-- then tells the equipment to do something --");
        Console.WriteLine();

        var start = await host.SendHostCommandAsync(
            "START",
            [("LOTID", StartedLot), ("PPID", "RECIPE-7")],
            cancellationToken);

        Console.WriteLine($"   S2F41 -> HCACK={start}");

        // Accepted is "done" and CompletionLater is "accepted, completion will be a collection
        // event". Both are success, which is the fact a host reading the raw byte is one typo away
        // from getting backwards - and IsAccepted is both.
        ok &= start.IsAccepted;

        if (equipment is not null)
        {
            // S2F42 also names the parameters it refused, and SendHostCommandAsync hands them back.
            // A name given twice is one this library's equipment will not choose between, so the
            // command is refused before START runs and the reply says which parameter and why.
            var refused = await host.SendHostCommandAsync(
                "START",
                [("LOTID", StartedLot), ("LOTID", "LOT-OTHER")],
                cancellationToken);

            Console.WriteLine(
                $"   S2F41 -> HCACK={refused}: {string.Join(", ", refused.Faults.Select(fault => $"{fault.Name} {fault.Acknowledgement}"))}");

            ok &= refused.Acknowledgement is GemHostCommandAcknowledgement.InvalidParameter
                && refused.Faults is [{ Name: "LOTID", Acknowledgement: GemCommandParameterAcknowledgement.IllegalValue }];
        }

        if (equipment is not null)
        {
            Console.WriteLine();
            Console.WriteLine("-- the equipment reports the event the host asked for --");
            Console.WriteLine();

            var sent = await equipment.TriggerEventAsync(ProcessEndEvent, cancellationToken);
            Console.WriteLine($"   S6F11 sent: {sent}");
            ok &= sent;

            await WaitUntilAsync(() => !Reports.IsEmpty, "the event report to arrive at the host");

            while (Reports.TryDequeue(out var report))
            {
                Console.WriteLine($"   {report}");
            }

            // Two lots end at once. Which one an event is about goes with the event, and the host's report
            // has it where it has the variable.
            ConcurrentQueue<string> lots = new();
            EventHandler<GemEventReportEventArgs> readingLots = (_, e) => lots.Enqueue(e.Reports[0].Values[1].GetString());

            host.EventReportReceived += readingLots;

            await Task.WhenAll(new[] { "LOT-A", "LOT-B" }.Select(lot => equipment.TriggerEventAsync(
                ProcessEndEvent,
                new Dictionary<uint, Func<SecsItem>> { [LotIdVariable] = () => SecsItem.A(lot) },
                cancellationToken).AsTask()));
            await WaitUntilAsync(() => lots.Count == 2, "both lots to be reported");
            host.EventReportReceived -= readingLots;

            Console.WriteLine($"   S6F11 twice: {string.Join(" and ", lots.Order())}");
            ok &= lots.Order().SequenceEqual(["LOT-A", "LOT-B"]);
            Reports.Clear();
        }

        Console.WriteLine();
        Console.WriteLine("-- checks the link without touching the machine --");
        Console.WriteLine();

        // The one message in GEM that changes nothing, which makes it the right first thing to
        // send when a link is behaving oddly: it proves a body crosses in both directions.
        var echoed = await host.LoopbackAsync(new byte[] { 0x00, 0x7F, 0xFF, 0x01 }, cancellationToken);
        Console.WriteLine($"   S2F25 -> echo matched: {echoed}");
        ok &= echoed;

        // Off-line and back. In between, the machine aborts whatever it is asked - the loopback as
        // much as a recipe - and says it went with the one event an off-line machine sends.
        var offline = await host.RequestOfflineAsync(cancellationToken);
        ok &= offline == GemOfflineAcknowledgement.Acknowledged;

        try
        {
            await host.LoopbackAsync(new byte[] { 0x01 }, cancellationToken);
            Console.WriteLine("   S2F25 -> answered off-line");
            ok = false;
        }
        catch (SecsRefusedException refused)
        {
            Console.WriteLine($"   S1F15 -> OFLACK={offline}, and then S2F25 -> {refused.Refusal}");
            ok &= refused.Refusal is SecsRefusal.Aborted;
        }

        var online = await host.RequestOnlineAsync(cancellationToken);
        Console.WriteLine($"   S1F17 -> ONLACK={online}");
        ok &= online == GemOnlineAcknowledgement.Accepted;

        // S2F21 is S2F41 with the detail taken out: same command table, same control-state rule,
        // and three codes where HCACK has seven. START answers CompletionLater above, and there is
        // no CMDA for that - so it comes back as CannotPerformNow, which is not what the machine
        // meant. The loss is the message's, not the library's, and a host that needs the
        // distinction sends S2F41 with an empty parameter list.
        var cmda = await host.SendRemoteCommandAsync("START", cancellationToken);
        Console.WriteLine($"   S2F21 -> CMDA={cmda} (HCACK {GemHostCommandAcknowledgement.CompletionLater} has nowhere to go)");
        ok &= cmda == GemRemoteCommandAcknowledgement.CannotPerformNow;

        // S2F19. What a code does is in the machine's documentation - this one documents reset 1 -
        // and Ok means accepted, not done: the machine answers before it
        // resets, because a reset that dropped the link first would lose this answer.
        var rac = await host.ResetAsync(1, cancellationToken);
        Console.WriteLine($"   S2F19 -> RAC={rac} (accepted; performed once the answer had gone)");
        ok &= rac == GemResetAcknowledgement.Ok;

        if (equipment is not null)
        {
            Console.WriteLine();
            Console.WriteLine("-- and the machine says the things nothing asked it for --");
            Console.WriteLine();

            // An exception is not an alarm. An alarm is a condition with a numeric ALID that S5F6
            // will report again; an exception is named by free text, nothing in stream 5 lists the
            // ones outstanding, and it can offer the host ways out - each of these last is one.
            ok &= await equipment.PostExceptionAsync(
                "PRESSURE-EXCURSION",
                "ALARM",
                "Chamber pressure spiked during pump-down",
                ["VENT", "PUMP-DOWN-AGAIN"],
                cancellationToken);

            // S6F3: the event again, with each value named instead of numbered by position. The
            // reports are the ones this host linked, and GemOptions.EventReportForm makes it, or
            // S6F13, the form of every event.
            ok &= await equipment.SendDiscreteVariableDataAsync(ProcessEndEvent, cancellationToken);

            // And the handshake in front of a send too big for one block. A question rather than
            // news, so it is never spooled: permission nobody is there to give is not permission.
            var grant = await equipment.InquireMultiBlockAsync(70_000, cancellationToken);
            Console.WriteLine($"   S6F5  -> GRANT6={grant}");
            ok &= grant == GemMultiBlockGrant.Ok;

            // S2F27, refused because nothing has told this machine how to start processing. The
            // default is the refusal, and a sample that overrode it would hide that.
            Console.WriteLine(
                $"   S2F27 -> CMDA={await host.InitiateProcessingAsync("RECIPE-1", location: 1, ["LOT-1.01"], cancellationToken)}");

            // S2F39 is S6F5 the other way round - a host asking the machine - and granted unless
            // the machine says otherwise.
            var block = await host.InquireMultiBlockAsync(41, 70_000, cancellationToken);

            Console.WriteLine($"   S2F39 -> GRANT={block}");
            ok &= block == GemGrant.Accepted;

            // S2F43 says what is held for this host while it is away: the event report, all of
            // stream 5, and nothing else.
            var selection = await host.SelectSpoolingAsync(
                [new GemSpoolSelection(6, [11]), new GemSpoolSelection(5, [])],
                cancellationToken);

            Console.WriteLine(
                $"   S2F43 -> RSPACK={selection.Acknowledgement}, {equipment.SpooledMessages.Count} message(s) held");

            ok &= selection.IsAccepted && equipment.SpooledMessages.Count == 5;

            // S2F59 reads the selection back. Stream 5 was asked for whole, and which functions that
            // is comes from the machine.
            var spooled = await host.ReadSpoolingAsync(cancellationToken);

            foreach (var one in spooled)
            {
                Console.WriteLine($"   S2F59 -> stream {one.Stream}: F{string.Join(", F", one.Functions)}");
            }

            ok &= spooled.Count == 2 && spooled[1].Functions is [11];

            // One stream in error refuses all of it, and the selection above stands.
            selection = await host.SelectSpoolingAsync(
                [new GemSpoolSelection(6, []), new GemSpoolSelection(1, [])],
                cancellationToken);

            Console.WriteLine(
                $"   S2F43 -> RSPACK={selection.Acknowledgement}, S{selection.Errors[0].Stream} {selection.Errors[0].Acknowledgement}");

            ok &= !selection.IsAccepted && equipment.SpooledMessages.Count == 5;

            // S6F17: the event report S6F15 reads, with each value's VID in front of it.
            using (var annotated = await host.RequestAnnotatedEventReportAsync(ProcessEndEvent, cancellationToken))
            {
                var read = GemHost.ReadEventReport(annotated);

                foreach (var report in read?.Reports ?? [])
                {
                    Console.WriteLine(
                        $"   S6F17 -> CEID {read!.EventId}, report {report.Id} of VID(s) {string.Join(", ", report.VariableIds!)}");
                }

                ok &= read is { Reports: [{ Values.Count: 2, VariableIds.Count: 2 }] };
            }

            // S6F21: and one report by its own number.
            using (var annotated = await host.RequestAnnotatedReportAsync(HostReport, cancellationToken))
            {
                foreach (var value in GemHost.ReadAnnotatedReport(annotated))
                {
                    Console.WriteLine($"   S6F21 -> VID {value}");
                }

                ok &= GemHost.ReadAnnotatedReport(annotated).Count == 2;
            }

            // S6F9: groups the machine makes up, under a form that says which value is which.
            GemDiscreteData Uniformity() => new(
                ProcessEndEvent,
                [new GemDiscreteDataSet("Uniformity", [
                    new GemDiscreteValue("Mean", SecsItem.F8(1.02d)),
                    new GemDiscreteValue("Sigma", SecsItem.F8(0.03d))])]);

            ok &= await equipment.SendFormattedVariableDataAsync(1, Uniformity(), cancellationToken);

            // S6F7: the same groups, asked for by the DATAID the machine has them under.
            equipment.AnswerDataTransfer = id => id == 41 ? Uniformity() : null;

            using (var filed = await host.RequestDataTransferAsync(41, cancellationToken))
            {
                var groups = GemHost.ReadDiscreteData(filed);

                Console.WriteLine($"   S6F7  -> DATAID 41 is {groups}: {string.Join(", ", groups!.DataSets[0].Values)}");
                ok &= groups.DataSets[0].Values.Count == 2;
            }

            using (var absent = await host.RequestDataTransferAsync(42, cancellationToken))
            {
                Console.WriteLine($"   S6F7  -> nothing under 42: {GemHost.ReadDiscreteData(absent) is null}");
                ok &= GemHost.ReadDiscreteData(absent) is null;
            }

            await WaitUntilAsync(() => !Reports.IsEmpty, "the exception post to arrive at the host");

            while (Reports.TryDequeue(out var report))
            {
                Console.WriteLine($"   {report}");
            }
        }

        Console.WriteLine();
        Console.WriteLine("-- and sends a recipe as bytes, which is the half of stream 7 E5 leaves open --");
        Console.WriteLine();

        // The unformatted half first, because it is the one most equipment implements: S7F1 asks
        // for room, S7F3 sends the bytes, S7F5 asks for them back. What the bytes mean is private
        // between this host and this machine - E5 says only that PPBODY is a B.
        var plainRecipe = Encoding.ASCII.GetBytes("STEP 1: pump down\nSTEP 2: etch 40s\n");

        var plainGrant = await host.InquireProcessProgramAsync("RECIPE-PLAIN", plainRecipe.Length, cancellationToken);

        Console.WriteLine($"   S7F1  -> PPGNT={plainGrant}");

        // Either answer is a pass, and the second one is what a machine that keeps its recipes in a
        // directory says the next time this sample runs: AlreadyHave is S7F1 doing its job, not a
        // fault. The equipment sample stores all three stream 7 halves on a disk now.
        ok &= plainGrant is GemProcessProgramGrant.Ok or GemProcessProgramGrant.AlreadyHave;

        var plainAck = await host.SendProcessProgramAsync("RECIPE-PLAIN", plainRecipe, cancellationToken);

        Console.WriteLine($"   S7F3  -> ACKC7={plainAck}");
        ok &= plainAck == GemProcessProgramAcknowledgement.Accepted;

        var plainBack = await host.RequestProcessProgramAsync("RECIPE-PLAIN", cancellationToken);

        Console.WriteLine($"   S7F5  -> {plainBack?.Length.ToString(CultureInfo.InvariantCulture) ?? "no"} byte(s) back");
        ok &= plainBack is { } plainFetched && plainFetched.Span.SequenceEqual(plainRecipe);

        // And one the machine has never heard of, which S7F6 answers with an empty PPBODY because
        // it carries no acknowledgement code at all.
        Console.WriteLine(
            $"   S7F5  -> {(await host.RequestProcessProgramAsync("NOPE", cancellationToken))?.Length.ToString(CultureInfo.InvariantCulture) ?? "no"} byte(s) for one that is not there");

        ok &= await host.RequestProcessProgramAsync("NOPE", cancellationToken) is null;

        Console.WriteLine();
        Console.WriteLine("-- and sends a recipe the standard gives a shape to --");
        Console.WriteLine();

        // A formatted process program is PPID, the model and revision it was written for, and a
        // list of CCODE commands - structure E5 defines, where S7F3 carries a block of bytes whose
        // meaning is private between this host and this machine.
        var recipe = new GemFormattedProcessProgram(
            "RECIPE-7",
            "BRBTOS-1",
            "0.1.0",
            [
                // A parameter is text, a flag or a number, and it comes back as the one it was.
                new(12, ["ZONE-1", 350.0]),
                new(13, [5, true]),
            ]);

        // The machine checks what it stores, and says what it found once it has answered S7F23.
        var checks = Channel.CreateUnbounded<GemProcessProgramVerification>();

        void OnChecked(object? sender, GemProcessProgramVerificationEventArgs e) => checks.Writer.TryWrite(e.Verification);

        host.ProcessProgramVerified += OnChecked;

        var ackc7 = await host.SendFormattedProcessProgramAsync(recipe, cancellationToken);
        Console.WriteLine($"   S7F23 -> ACKC7={ackc7}");
        ok &= ackc7 == GemProcessProgramAcknowledgement.Accepted;

        var back = await host.RequestFormattedProcessProgramAsync("RECIPE-7", cancellationToken);
        Console.WriteLine($"   S7F25 -> {back?.ToString() ?? "no such program"}");
        ok &= back?.Commands.Count == 2;

        var afterSending = await checks.Reader.ReadAsync(cancellationToken);
        Console.WriteLine($"   S7F27 <- {afterSending}");
        ok &= afterSending is { ProgramId: "RECIPE-7", IsAccepted: true };

        // What does the machine take? Its command codes, each with the parameters it has and the
        // limits on them - enough for a host to check a recipe before it sends one.
        var capabilities = await host.ReadProcessCapabilitiesAsync(cancellationToken);
        Console.WriteLine($"   S7F21 -> {capabilities}: {string.Join("; ", capabilities.Commands)}");
        ok &= new GemCapabilityVerifier(capabilities).Verify(recipe).IsAccepted;

        // Or the machine checks it, and keeps nothing. S7F32 says only that it took the recipe to
        // check; what is wrong with it comes in S7F27, one entry for each error.
        var tooHot = new GemFormattedProcessProgram("RECIPE-8", "BRBTOS-1", "9.9.9", [new(12, ["ZONE-1", 900.0]), new(14, [])]);
        var tookIt = await host.VerifyProcessProgramAsync(tooHot, cancellationToken);
        Console.WriteLine($"   S7F31 -> ACKC7={tookIt}");
        ok &= tookIt == GemProcessProgramAcknowledgement.Accepted;

        var afterCheck = await checks.Reader.ReadAsync(cancellationToken);

        foreach (var error in afterCheck.Errors)
        {
            Console.WriteLine($"   S7F27 <- {afterCheck.ProgramId}: {error}");
        }

        ok &= afterCheck.Errors.Count == 3;
        host.ProcessProgramVerified -= OnChecked;

        // In which forms is a recipe there? A length for each, and nought for one that is not.
        var available = await host.ReadProcessProgramAvailabilityAsync("RECIPE-7", cancellationToken);
        Console.WriteLine($"   S7F33 -> {available}");
        ok &= available is { UnformattedLength: 0, FormattedLength: > 0 };

        ok &= !(await host.ReadProcessProgramAvailabilityAsync("RECIPE-8", cancellationToken)).IsAvailable;

        // The directory, which names the programs of both halves.
        var programDirectory = await host.ListProcessProgramsAsync(cancellationToken);
        Console.WriteLine($"   S7F19 -> {string.Join(", ", programDirectory)}");
        ok &= programDirectory.Contains("RECIPE-7") && programDirectory.Contains("RECIPE-PLAIN");

        // Which program is for which material? The host says so, and then the machine can be asked
        // about a lot rather than about a recipe.
        GemProcessMatrixEntry[] matrixEntries = [new("RECIPE-PLAIN", [StartedLot, "LOT-SPARE"]), new("RECIPE-7", ["LOT-OTHER"])];

        var matrixTaken = await host.UpdateProcessMatrixAsync(matrixEntries, cancellationToken);
        var matrixHeld = await host.ReadProcessMatrixAsync(cancellationToken);
        var forLot = await host.ReadProgramForMaterialAsync(StartedLot, cancellationToken);
        var forNobody = await host.ReadProgramForMaterialAsync("LOT-NOBODY-KNOWS", cancellationToken);
        var withBody = await host.RequestProgramForMaterialAsync(StartedLot, cancellationToken);

        Console.WriteLine($"   S7F11 -> ACKC7={matrixTaken}");
        Console.WriteLine($"   S7F9  -> {string.Join("; ", matrixHeld)}");
        Console.WriteLine($"   S7F7  -> {forLot} for {StartedLot}, {forNobody ?? "nothing"} for a lot nobody knows");
        Console.WriteLine($"   S7F35 -> {withBody}");
        ok &= matrixTaken == GemProcessProgramAcknowledgement.Accepted
            && matrixHeld.Count == 2
            && forLot == "RECIPE-PLAIN"
            && forNobody is null
            && withBody is { ProgramId: "RECIPE-PLAIN", Body.Length: > 0 };

        var entryTaken = await host.DeleteProcessMatrixEntriesAsync([new("RECIPE-PLAIN", ["LOT-SPARE"])], cancellationToken);
        var notThere = await host.DeleteProcessMatrixEntriesAsync([new("RECIPE-PLAIN", ["LOT-SPARE"])], cancellationToken);

        Console.WriteLine($"   S7F13 -> ACKC7={entryTaken}, and {notThere} the second time");
        ok &= (entryTaken, notThere) == (GemProcessProgramAcknowledgement.Accepted, GemProcessProgramAcknowledgement.NotFound);

        // How the machine uses the matrix is a mode, and what each one means is the machine's own.
        // The machine in this process has mode 1, and the equipment sample has none.
        var matrixMode = await host.SelectProcessMatrixModeAsync(1, cancellationToken);

        Console.WriteLine($"   S7F15 -> ACKC7={matrixMode}");
        ok &= matrixMode == (equipment is null ? GemProcessProgramAcknowledgement.ModeUnsupported : GemProcessProgramAcknowledgement.Accepted);

        if (equipment is not null)
        {
            Console.WriteLine();
            Console.WriteLine("-- and the machine asks this host which program a lot needs --");
            Console.WriteLine();

            // The same rows, sent by the other end. A lot has arrived that nobody told the machine about.
            var named = await equipment.HostProcessPrograms.FindForMaterialAsync(StartedLot, cancellationToken);
            var fromHost = await equipment.HostProcessPrograms.RequestForMaterialAsync(StartedLot, cancellationToken);
            var unknown = await equipment.HostProcessPrograms.FindForMaterialAsync("LOT-NOBODY-KNOWS", cancellationToken);

            Console.WriteLine($"   S7F7  <- {named} for {StartedLot}, {unknown ?? "nothing"} for a lot nobody knows");
            Console.WriteLine($"   S7F35 <- {fromHost}");
            ok &= named == HostProgram && unknown is null && fromHost?.Body.Span.SequenceEqual(HostProgramBody) == true;

            // And an operator has changed it at the machine, and the host is to keep the new one.
            var room = await equipment.HostProcessPrograms.InquireAsync(HostProgram, 3, cancellationToken);
            var keptByHost = await equipment.HostProcessPrograms.SendAsync(HostProgram, new byte[] { 1, 2, 3 }, cancellationToken);

            Console.WriteLine($"   S7F1  <- PPGNT={room}");
            Console.WriteLine($"   S7F3  <- ACKC7={keptByHost}");
            ok &= room == GemProcessProgramGrant.AlreadyHave && keptByHost == GemProcessProgramAcknowledgement.Accepted;

            Console.WriteLine();
            Console.WriteLine("-- and the exception posted earlier is recovered from --");
            Console.WriteLine();

            // The host picks one of the ways out it was offered; accepted says the machine has
            // started, and S5F15 says how it ended.
            equipment.AnswerExceptionRecovery = static (_, action) => action == "PUMP-DOWN-AGAIN"
                ? GemExceptionRecoveryResult.Accept()
                : GemExceptionRecoveryResult.Refuse(38, $"{action} is not on offer");

            var vent = await host.RecoverExceptionAsync("PRESSURE-EXCURSION", "VENT", cancellationToken);
            var pump = await host.RecoverExceptionAsync("PRESSURE-EXCURSION", "PUMP-DOWN-AGAIN", cancellationToken);

            Console.WriteLine($"   S5F13 VENT -> {vent}");
            Console.WriteLine($"   S5F13 PUMP-DOWN-AGAIN -> {pump}");
            ok &= !vent.Accepted && pump.Accepted;

            await equipment.NotifyExceptionRecoveryCompleteAsync(
                "PRESSURE-EXCURSION",
                GemExceptionRecoveryResult.Accept(),
                cancellationToken);

            await equipment.ClearExceptionAsync(
                "PRESSURE-EXCURSION",
                "ALARM",
                "Chamber pressure is back",
                cancellationToken);

            // And terminal 2 shows one block at a time, so an S10F5 for it has to be sent again as
            // S10F3s. ACKC10 has no code that says so.
            await equipment.ReportMultiBlockNotAllowedAsync(2, cancellationToken);

            await WaitUntilAsync(() => Reports.Count >= 3, "the stream 5 and 10 notices to arrive");

            while (Reports.TryDequeue(out var report))
            {
                Console.WriteLine($"   {report}");
            }
        }

        if (equipment is not null)
        {
            Console.WriteLine();
            Console.WriteLine("-- and asks to be told when the pressure crosses a limit --");
            Console.WriteLine();

            // The pressure is below both numbers, so it has a side to cross from. One that started
            // between them would have none until it left.
            //
            // The limit is the host's; the event is the machine's, because S2F45 carries no CEID.
            var limits = await host.DefineVariableLimitsAsync(
                [new GemVariableLimitDefinition(PressureVariable, [new GemVariableLimit(1, 1_050d, 1_100d)])],
                cancellationToken);

            Console.WriteLine($"   S2F45 -> {limits}");
            ok &= limits.IsAccepted;

            var attributes = await host.ReadVariableLimitsAsync([], cancellationToken);
            Console.WriteLine($"   S2F47 -> {string.Join("; ", attributes.Select(a => $"{a}, {a.Limits[0]}"))}");
            ok &= attributes.Count == 1;

            var crossings = 0;

            void OnLimit(object? sender, GemEventReportEventArgs e)
            {
                if (e.EventId == PressureLimitEvent)
                {
                    Interlocked.Increment(ref crossings);
                    Console.WriteLine($"   S6F11 -> CEID {e.EventId}: the pressure crossed the limit");
                }
            }

            host.EventReportReceived += OnLimit;

            try
            {
                ok &= await host.LinkEventsAsync([(PressureLimitEvent, [HostReport])], cancellationToken)
                    == GemLinkReportAcknowledgement.Accepted;

                ok &= await host.EnableEventsAsync(true, [PressureLimitEvent], cancellationToken)
                    == GemEnableEventAcknowledgement.Accepted;

                // The first check records which side the value is on - there is nothing to have
                // crossed from - and the second is the crossing.
                await equipment.CheckLimitsAsync(PressureVariable, cancellationToken);

                Volatile.Write(ref _pressure, 1_200d);
                await equipment.CheckLimitsAsync(PressureVariable, cancellationToken);

                await WaitUntilAsync(() => Volatile.Read(ref crossings) == 1, "the crossing to reach the host");

                // And coming back between the two numbers is not another crossing: they are the
                // limit's deadband, and the value has to reach the lower one.
                Volatile.Write(ref _pressure, 1_075d);
                await equipment.CheckLimitsAsync(PressureVariable, cancellationToken);

                ok &= Volatile.Read(ref crossings) == 1;
            }
            finally
            {
                host.EventReportReceived -= OnLimit;
            }
        }

        if (equipment is not null)
        {
            Console.WriteLine();
            Console.WriteLine("-- and asks for a value on an interval rather than asking for it --");
            Console.WriteLine();

            // Four samples half a second apart, two to a message: the equipment samples on its own
            // clock and sends a group when it has one. Unlike the tests, this runs on the real
            // clock, so it takes the two seconds it says it will.
            var groups = 0;
            var samples = 0;

            void OnTrace(object? sender, GemTraceDataEventArgs e)
            {
                // Read inside the handler: the samples are a view into the message that arrived.
                Interlocked.Increment(ref groups);
                Interlocked.Add(ref samples, e.Samples!.Count);

                Console.WriteLine($"   S6F1  -> {e}, last value {e.Samples[^1][0].FirstValueOrDefault<double>():F2}");
            }

            host.TraceDataReceived += OnTrace;

            try
            {
                var tiaack = await host.StartTraceAsync(
                    new GemTraceRequest(1, TimeSpan.FromMilliseconds(500), 4, 2, [PressureVariable]),
                    cancellationToken);

                Console.WriteLine($"   S2F23 -> TIAACK={tiaack}");
                ok &= tiaack == GemTraceAcknowledgement.Accepted;

                // S2F63, before the last group: a trace that has sent everything is over. A host that
                // restarted asks this to learn how many variables each sample has.
                var running = await host.ReadTracesAsync([1, 99], cancellationToken);

                Console.WriteLine($"   S2F63 -> {running[0]}; {running[1]}");
                ok &= running[0].VariableIds is [PressureVariable] && running[1].TotalSamples == 0;

                await WaitUntilAsync(() => Volatile.Read(ref groups) == 2, "both trace groups to arrive");

                ok &= Volatile.Read(ref samples) == 4;
            }
            finally
            {
                host.TraceDataReceived -= OnTrace;
            }

            Console.WriteLine();
            Console.WriteLine("-- and then for a whole report on an interval, until an event ends it --");
            Console.WriteLine();

            // Stream 17: one report beside whatever is defined, and a trace of it that begins now and
            // is over when the process ends. The event need not be enabled, and nothing reports it.
            const uint TracedReport = 6_100;
            var reported = 0;

            void OnTraceReport(object? sender, GemTraceReportEventArgs e)
            {
                Interlocked.Add(ref reported, e.Samples.Count);
                Console.WriteLine($"   S6F27 -> {e}, report {e.Samples[^1][0].Id} has {e.Samples[^1][0].Values.Count} value(s)");
            }

            host.TraceReportReceived += OnTraceReport;

            try
            {
                var defined = await host.CreateReportAsync(TracedReport, [PressureVariable, LotIdVariable], cancellationToken: cancellationToken);
                var traced = await host.CreateTraceAsync(
                    new GemReportTrace
                    {
                        Id = 1,
                        ReportIds = [TracedReport],
                        Period = TimeSpan.FromMilliseconds(250),
                        GroupSize = 2,
                        StopEventId = ProcessEndEvent,
                        DeletesItself = true,
                    },
                    cancellationToken);

                Console.WriteLine($"   S17F1 -> {defined}; S17F5 -> {traced}");
                ok &= defined.IsSuccessful && traced.IsSuccessful;

                await WaitUntilAsync(() => Volatile.Read(ref reported) >= 2, "a group of the trace to arrive");

                using (var asked = await host.RequestTraceReportAsync(1, cancellationToken))
                {
                    var now = GemHost.ReadTraceReport(asked);

                    Console.WriteLine($"   S6F29 -> {now}");
                    ok &= now.Reports is [{ Id: TracedReport }] && now.ErrorCode == GemReportErrors.None;
                }

                await equipment.TriggerEventAsync(ProcessEndEvent, cancellationToken);

                // It deletes itself, so there is nothing left of that name to delete. That is done on the
                // equipment's own loop, though, and a host this quick may still get there first.
                var deleted = await host.DeleteTracesAsync([1], cancellationToken);
                var undefined = await host.DeleteReportsAsync([TracedReport], cancellationToken);

                Console.WriteLine($"   S17F7 -> {deleted}; S17F3 -> {undefined}");
                ok &= (deleted.IsAccepted || deleted.Faults is [{ ErrorCode: GemReportErrors.UnknownTrace }]) && undefined.IsAccepted;
            }
            finally
            {
                host.TraceReportReceived -= OnTraceReport;
            }
        }

        Console.WriteLine();
        Console.WriteLine("-- and has a word with whoever is standing at the machine --");
        Console.WriteLine();

        // Accepted means the equipment took it for display, not that anybody has read it. The
        // other two codes are worth telling apart: WillNotDisplay is a decision the machine made,
        // TerminalNotAvailable is a fault, and only the second is worth retrying.
        var display = await host.DisplayTerminalMessageAsync(
            ["Lot LOT-2026-1115 is loaded.", string.Empty, "Press START when the cassette is seated."],
            terminalId: 0,
            cancellationToken);

        Console.WriteLine($"   S10F5 -> ACKC10={display}");
        ok &= display == GemTerminalAcknowledgement.Accepted;

        if (equipment is not null)
        {
            // Now somebody has: the lamp goes out, and the host gets the event.
            var waiting = equipment.UnrecognizedMessages.Count;
            var wasReported = await equipment.RecognizeMessageAsync(0, cancellationToken);

            Console.WriteLine($"   S6F11 -> {waiting} message(s) waiting, now read, the host {(wasReported ? "knows" : "was not told")}");
            ok &= waiting == 1 && wasReported && equipment.UnrecognizedMessages.Count == 0;

            // And back the other way. This is the one inbound message with a person waiting on the
            // other end of it, which is why the host's handler gets to answer it rather than
            // having an acknowledgement sent on its behalf.
            var typed = await equipment.SendTerminalRequestAsync("cassette jammed in load port 2", 0, cancellationToken);

            Console.WriteLine($"   S10F1 -> ACKC10={typed}");
            ok &= typed == GemTerminalAcknowledgement.Accepted;

            // A machine may ask for the time as well as be told it.
            var synchronized = await equipment.SynchronizeClockAsync(cancellationToken);

            Console.WriteLine($"   S2F17 -> the machine's clock {(synchronized ? "is the host's" : "was not set")}");
            ok &= synchronized;

            while (Reports.TryDequeue(out var report))
            {
                Console.WriteLine($"   {report}");
            }
        }

        if (mapper is not null && mapHost is not null)
        {
            Console.WriteLine();
            Console.WriteLine("-- and the prober maps a wafer, which runs the other way round --");
            Console.WriteLine();

            // Every message in this block is sent by the equipment. Stream 12 is E5 rather than
            // E30 and inverts the directions: a prober knows which die it probed, so it is the
            // active party and the host answers.
            var setup = await mapper.SendSetupAsync(
                new WaferMapSetup
                {
                    MaterialId = "W01",
                    IdType = WaferMapIdType.WaferId,
                    FlatNotchLocation = 180,
                    Origin = WaferMapOrigin.UpperLeft,
                    ReferencePoints = [new WaferMapPosition(-15_000, 0), new WaferMapPosition(15_000, 60_000)],
                    DieUnits = "um",
                    DieSizeX = 5_400,
                    DieSizeY = 7_200,
                    RowCount = 3,
                    ColumnCount = 4,
                    NullBinCode = (byte)'.',
                    ProcessDieCount = 10,
                    ProcessAxis = WaferMapProcessAxis.RowsFromTopIncreasing,
                    BinFormat = WaferMapBinFormat.Text,
                },
                cancellationToken);

            Console.WriteLine($"   S12F1  -> SDACK={setup}");
            ok &= setup == WaferMapSetupAcknowledgement.Accepted;

            // The cheap place to be refused: the inquire carries the length of what is coming, so a
            // host with no room says so before a quarter of a million bins arrive.
            var grant = await mapper.InquireTransmitAsync(
                new WaferMapTransmitInquiry
                {
                    MaterialId = "W01",
                    MapFormat = WaferMapFormat.Rows,
                    MessageLength = 96,
                },
                cancellationToken);

            Console.WriteLine($"   S12F5  -> GRNT1={grant}");
            ok &= grant == WaferMapTransmitGrant.Granted;

            // Three rows, and the middle one probed right to left, so it starts at the right. The
            // bins travel as characters, and the last row has two places with no die.
            var sent = await mapper.SendRowDataAsync(
                new WaferMapRowData
                {
                    MaterialId = "W01",
                    BinFormat = WaferMapBinFormat.Text,
                    Rows =
                    [
                        new WaferMapRow { Start = new(0, 0), Bins = "1121"u8.ToArray() },
                        new WaferMapRow { Start = new(3, 1), IsDecreasing = true, Bins = "1411"u8.ToArray() },
                        new WaferMapRow { Start = new(0, 2), Bins = "11.."u8.ToArray() },
                    ],
                },
                cancellationToken);

            Console.WriteLine($"   S12F7  -> MDACK={sent}");
            ok &= sent == WaferMapDataAcknowledgement.Accepted;

            // And read back what the host now holds, which is the same map through the other half
            // of the codec.
            var mapBack = await mapper.RequestRowDataAsync(
                new WaferMapDataRequest { MaterialId = "W01" },
                cancellationToken);

            Console.WriteLine($"   S12F13 -> {mapBack?.Rows.Count ?? 0} row(s) came back");
            ok &= mapBack is not null && mapBack.Rows.Count == 3;

            if (mapBack is not null)
            {
                foreach (var row in mapBack.Rows)
                {
                    var bins = string.Concat(row.Bins.ToArray().Select(bin => (char)bin));
                    Console.WriteLine($"      {row.Start}, x {(row.IsDecreasing ? "decreasing" : "increasing")}: {bins}");
                }
            }

            // Every S12F19 says that something is wrong. The host was asked for a wafer it has never
            // heard of, answered with no map, and says why in a message that expects no reply.
            var missing = await mapper.RequestRowDataAsync(
                new WaferMapDataRequest { MaterialId = "W99" },
                cancellationToken);

            Console.WriteLine($"   S12F13 -> {(missing is null ? "no map" : "a map")} for W99");
            ok &= missing is null;

            WaferMapError? reported = null;
            mapper.ErrorReported += (_, args) => reported = args.Error;

            await mapHost.ReportErrorAsync(WaferMapError.IdNotFound, cancellationToken: cancellationToken);
            await WaitUntilAsync(() => reported is not null, "the map error report to arrive");

            Console.WriteLine($"   S12F19 <- MAPER={reported}");
            ok &= reported == WaferMapError.IdNotFound;
        }

        if (materialEquipment is not null && materialHost is not null)
        {
            Console.WriteLine();
            Console.WriteLine("-- and asks the machine what material it is holding --");
            Console.WriteLine();

            // Stream 3, where both ends send. This is the host asking.
            var status = await materialHost.RequestStatusAsync(cancellationToken);

            foreach (var piece in status.Material)
            {
                // Null is a quantity nobody gave, or one this end could not read. Nought is none left.
                Console.WriteLine(
                    $"   S3F1  -> {piece.MaterialId} at location {piece.Location}, {piece.Quantity?.ToString(CultureInfo.InvariantCulture) ?? "some"} {status.Format}");
            }

            ok &= status.Material.Any(piece => piece.MaterialId == StartedLot);

            foreach (var piece in (await materialHost.RequestTimeToCompletionAsync(cancellationToken)).Material)
            {
                // A number, in whatever unit the machine counts in: nobody gives TTC one.
                Console.WriteLine(
                    $"   S3F3  -> {piece.MaterialId} has {piece.TimeToCompletion?.ToString(CultureInfo.InvariantCulture) ?? "an unknown time"} left");
            }

            // And the machine asking. It has something at port 1 and wants to know what; this host has
            // to look that up, so it says that the name will come, and sends it.
            materialHost.AnswerMaterialIdRequest = static _ => new MaterialIdAnswer
            {
                Acknowledgement = MaterialIdRequestAcknowledgement.WillBeSent,
            };

            var asked = await materialEquipment.RequestMaterialIdAsync(1, cancellationToken);
            var named = await materialHost.SendMaterialIdAsync(1, StartedLot, cancellationToken);

            Console.WriteLine($"   S3F11 <- port 1: MIDRA={asked.Acknowledgement}");
            Console.WriteLine($"   S3F13 -> port 1 is {StartedLot}: MIDAC={named}");
            ok &= asked.Acknowledgement == MaterialIdRequestAcknowledgement.WillBeSent
                && named == MaterialIdAcknowledgement.Accepted;

            // One wafer short, which is what S3F7 is for.
            MaterialCount? lost = null;
            materialHost.MaterialLost += (_, args) => lost = args.Material;

            var acknowledged = await materialEquipment.ReportLostAsync(
                new MaterialCount { Format = MaterialFormat.Wafers, Quantity = 1, MaterialId = StartedLot },
                cancellationToken);

            Console.WriteLine($"   S3F7  <- {lost?.Quantity} {lost?.Format} of {lost?.MaterialId} missing (ACKC3={acknowledged})");
            ok &= lost?.MaterialId == StartedLot && acknowledged == MaterialAcknowledgement.Accepted;
        }

        // All of them arrive together or not at all: the socket mode passes null for each, because
        // the two ends of a handoff are two processes there.
        if (sendingEnd is not null
            && receivingEnd is not null
            && machineJobs is not null
            && hostJobs is not null
            && etcher is not null
            && vehicle is not null)
        {
            Console.WriteLine();
            Console.WriteLine("-- and hands a piece of material over, which is stream 4 --");
            Console.WriteLine();

            // Both ends are the same type, and only this demonstration calls one of them the sender.
            MaterialHandoffEventArgs? heard = null;

            receivingEnd.HandoffReported += (_, args) => heard = args;

            var offered = await sendingEnd.OfferAsync(1, StartedLot, cancellationToken);
            var refused = await sendingEnd.OfferAsync(2, StartedLot, cancellationToken);

            Console.WriteLine($"   S4F1  -> port 1: RSACK={offered}");
            Console.WriteLine($"   S4F1  -> port 2: RSACK={refused}");
            ok &= offered == MaterialSendAcknowledgement.Accepted && refused == MaterialSendAcknowledgement.PortOccupied;

            // The other seven steps have no reply. What says that one was heard is the step after it.
            await sendingEnd.ReportAsync(MaterialHandoffStep.SendMaterial, 1, StartedLot, cancellationToken);
            await receivingEnd.ReportAsync(MaterialHandoffStep.MaterialReceived, 1, StartedLot, cancellationToken);
            await sendingEnd.ReportAsync(MaterialHandoffStep.HandshakeComplete, 1, StartedLot, cancellationToken);
            await WaitUntilAsync(
                () => heard?.Step == MaterialHandoffStep.HandshakeComplete,
                "the handshake to finish");

            Console.WriteLine($"   S4F5  -> {heard}");

            // Then a transfer that a host schedules. The machine has to be told how: what a job does is
            // its own business, and until somebody says so it refuses.
            machineJobs.AnswerCreate = static request => new MaterialTransferJobCreated
            {
                IsAccepted = true,
                JobId = 7,
                TransferIds = [.. Enumerable.Range(1, request.Transfers.Count).Select(static place => (uint)place)],
            };

            machineJobs.AnswerCommand = static (job, command, _) => command == MaterialTransferCommands.StartHandoff
                ? new MaterialTransferResult { IsAccepted = true }
                : new MaterialTransferResult
                {
                    IsAccepted = false,
                    Errors = [new ServiceError(ServiceErrorCodes.CommandNotValidForState, $"job {job} has not started")],
                };

            var movement = new MaterialTransfer
            {
                Link = 41,
                Port = 1,
                ObjectName = "CAR-001",
                Role = MaterialTransferRole.Primary,
                PartnerName = "AGV-3",
                PartnerPort = 2,
                Direction = MaterialTransferDirection.Send,
                Type = MaterialTransferType.Passive,
            };

            var created = await hostJobs.CreateAsync(
                new MaterialTransferJobRequest { JobName = "JOB-7", Transfers = [movement] },
                cancellationToken);

            Console.WriteLine($"   S4F19 -> {movement}: {created}");

            var tooSoon = await hostJobs.SendCommandAsync(created.JobId!.Value, MaterialTransferCommands.Pause, cancellationToken: cancellationToken);
            var started = await hostJobs.SendCommandAsync(created.JobId.Value, MaterialTransferCommands.StartHandoff, cancellationToken: cancellationToken);

            Console.WriteLine($"   S4F21 -> PAUSE: {tooSoon}");
            Console.WriteLine($"   S4F21 -> STARTHANDOFF: {started}");
            ok &= created.IsAccepted && !tooSoon.IsAccepted && started.IsAccepted;

            // What the two machines then say to each other. The host gave the vehicle a job with the
            // same link in it, which is how each knows what the other is talking about.
            MaterialTransferReadyEventArgs? ready = null;
            MaterialTransferNoticeEventArgs? step = null;

            vehicle.PartnerReady += (_, args) => ready = args;
            vehicle.NoticeReceived += (_, args) => step = args;
            etcher.NoticeReceived += (_, args) => step = args;

            await etcher.ReportReadyAsync("ETCH-1", movement, cancellationToken: cancellationToken);
            await WaitUntilAsync(() => ready is not null, "the vehicle to hear that the machine is ready");

            Console.WriteLine($"   S4F27 -> {ready!.EquipmentName} is ready for {ready.Transfer}");

            await etcher.SendCommandAsync(41, 1, "LOAD", [new MaterialCommandParameter("ARM", "UPPER")], cancellationToken);
            await WaitUntilAsync(() => step?.Notice == MaterialTransferNotice.Command, "the handoff command to arrive");

            Console.WriteLine($"   S4F29 -> {step} {step!.Command}, number {step.Index}");

            await vehicle.ReportCommandCompleteAsync(41, step.Index!.Value, cancellationToken: cancellationToken);
            await WaitUntilAsync(() => step.Notice == MaterialTransferNotice.CommandComplete, "the command to be done");

            Console.WriteLine($"   S4F31 <- {step}, HOACK={step.IsSuccessful}");

            await vehicle.ReportVerifiedAsync(
                41,
                [new ServiceError(ServiceErrorCodes.MissingCarrier, "the carrier is not on the arm")],
                cancellationToken);
            await WaitUntilAsync(() => step.Notice == MaterialTransferNotice.Verified, "the verification to arrive");

            Console.WriteLine($"   S4F33 <- {step}, HOACK={step.IsSuccessful}: {step.Errors[0]}");
            ok &= ready.Transfer.Link == step.Link && step.IsSuccessful == false;

            // And the host hears how its job ended.
            MaterialTransferJobAlertEventArgs? alerted = null;

            hostJobs.JobAlerted += (_, args) => alerted = args;

            await machineJobs.AlertAsync(
                created.JobId.Value,
                "JOB-7",
                MaterialTransferJobMilestone.Completed,
                step.Errors,
                cancellationToken);

            Console.WriteLine($"   S4F23 <- {alerted?.JobName}: {alerted?.Milestone}, TRACK={alerted?.IsSuccessful}");
            ok &= alerted is { Milestone: MaterialTransferJobMilestone.Completed, IsSuccessful: false };
        }

        if (dataSets is not null)
        {
            Console.WriteLine();
            Console.WriteLine("-- and opens data sets by name and reads them in blocks, which is stream 13 --");
            Console.WriteLine();

            // Open, read until the end, close. The machine divided its log into records, and they come whole.
            var log = await dataSets.Host.ReceiveAsync("CHAMBER-LOG", cancellationToken: cancellationToken);

            Console.WriteLine($"   S13F3  -> {log.Acknowledgement}, and S13F5 -> {log.DataSet?.Content.RecordCount} record(s)");
            ok &= log.DataSet is { Content: { RecordType: DataSetRecordType.Discrete, RecordCount: 3 } };

            for (var record = 0; record < log.DataSet?.Content.RecordCount; record++)
            {
                Console.WriteLine($"             {log.DataSet.Content.GetRecordText(record)}");
            }

            // Nothing in the stream lists what there is, so a wrong name is found out by opening it.
            var missing = await dataSets.Host.OpenAsync("NO-SUCH-LOG", cancellationToken: cancellationToken);

            Console.WriteLine($"   S13F3  -> {missing.Acknowledgement}");
            ok &= missing.Acknowledgement == DataSetAcknowledgement.UnknownDataSet;

            // Sending is an offer. The machine says yes, and then it is the one that opens, reads and closes:
            // what this end sees is that somebody has read to the end.
            DataSetClosedEventArgs? taken = null;

            dataSets.Host.Closed += (_, args) => taken = args;

            var offered = await dataSets.Host.OfferProgramAsync("RECIPE-LONG", cancellationToken: cancellationToken);

            await WaitUntilAsync(() => taken is not null, "the machine to read the program");

            Console.WriteLine($"   S7F37  -> {offered}, and S13F3 <- the machine read {taken!.Name}, to the end: {taken.IsComplete}");
            ok &= offered == LargeProcessProgramAcknowledgement.Accepted && taken.IsComplete;

            // The other direction starts with a question, so that the machine can say no before anything is open.
            // The machine saves what it read after it closed it, so that is waited for as well.
            var ready = LargeProcessProgramAcknowledgement.ProgramNotFound;

            for (var attempt = 0; attempt < 50 && ready == LargeProcessProgramAcknowledgement.ProgramNotFound; attempt++)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(20), cancellationToken);
                ready = await dataSets.Host.RequestProgramAsync("RECIPE-LONG", cancellationToken: cancellationToken);
            }

            var returned = await dataSets.Host.ReceiveAsync("RECIPE-LONG", DataSetKind.ProcessProgram, cancellationToken);

            Console.WriteLine($"   S7F41  -> {ready}, and back come {returned.DataSet?.Content.Length} bytes");
            ok &= ready == LargeProcessProgramAcknowledgement.Accepted && returned.DataSet?.Content.Length == 200_000;

            // A table is rows of items under named columns. What was read is gone when the callback returns.
            var setpoints = string.Empty;
            var given = await dataSets.Tables.RequestAsync(
                new DataTableRequest { Type = SetpointTable.Type, Id = SetpointTable.Id },
                table => setpoints = SetpointTable.Print(table),
                cancellationToken);

            Console.WriteLine($"   S13F15 -> {setpoints}");
            ok &= given.IsAccepted;

            var changed = await dataSets.Tables.SendAsync(
                new DataTableTransfer
                {
                    Command = DataTableCommand.ReplaceRows,
                    Table = new DataTable
                    {
                        Type = SetpointTable.Type,
                        Id = SetpointTable.Id,
                        Columns = ["Step", "Pressure"],
                        Rows = [[SecsItem.U1(2), SecsItem.F8(38.0)]],
                    },
                },
                cancellationToken);

            await dataSets.Tables.RequestAsync(
                new DataTableRequest { Type = SetpointTable.Type, Id = SetpointTable.Id },
                table => setpoints = SetpointTable.Print(table),
                cancellationToken);

            Console.WriteLine($"   S13F13 -> accepted: {changed.IsAccepted}, and now {setpoints}");
            ok &= changed.IsAccepted && setpoints.EndsWith("step 2 at 38.0", StringComparison.Ordinal);

            // And the machine offers, which only the loopback can make it do.
            if (dataSets.Machine is { } machine)
            {
                DataSetReceivedEventArgs? came = null;

                dataSets.Host.Received += (_, args) => came = args;

                var answer = await machine.OfferAsync("CHAMBER-LOG", cancellationToken);

                await WaitUntilAsync(() => came is not null, "the host to have the machine's log");

                Console.WriteLine($"   S13F1  <- {answer}, and the host kept {came!.Name}: {came.IsSaved}");
                ok &= came.IsSaved;
            }
        }

        if (subsystems is not null)
        {
            Console.WriteLine();
            Console.WriteLine("-- and reads a carrier's tag, which is stream 18 --");
            Console.WriteLine();

            // The head at the port. A reader never says that a carrier has come, so a host asks.
            var carrier = await subsystems.ReadIdAsync("01", cancellationToken);

            Console.WriteLine($"   S18F9  -> {carrier.Result}: {carrier.Id}, and the head is {carrier.Status.Head}");
            ok &= carrier.Id == "FOUP-0042";

            var nobody = await subsystems.ReadIdAsync("09", cancellationToken);

            Console.WriteLine($"   S18F9  -> {nobody.Result} for a head there is none of");
            ok &= nobody.Result == SubsystemResult.CommunicationError;

            // A value comes back with no name beside it, so the names that were asked for are what says
            // which is which.
            await subsystems.ReadAttributesAsync(
                "01",
                ["HeadID", "HeadCondition"],
                values => Console.WriteLine($"   S18F1  -> head {values[0].GetString()} is {values[1].GetString()}"),
                cancellationToken);

            var wrote = await subsystems.WriteDataAsync(
                new SubsystemDataWrite { TargetId = "01", Segment = "LOT", Data = "LOT-8   "u8.ToArray() },
                cancellationToken);
            var lot = await subsystems.ReadDataAsync(
                new SubsystemDataRequest { TargetId = "01", Segment = "LOT" },
                cancellationToken);

            Console.WriteLine($"   S18F7  -> {wrote.Result}, and S18F5 reads {Encoding.ASCII.GetString(lot.Data.Span)}");
            ok &= wrote.IsNormal && lot.Data.Span.SequenceEqual("LOT-8   "u8);

            var changed = await subsystems.CommandAsync(
                SubsystemCommand.ChangeState("00", SubsystemCommand.Maintenance),
                cancellationToken);

            Console.WriteLine($"   S18F13 -> {changed.Result}, and the reader is {changed.Status.Operational}");
            ok &= changed.Status.Operational == "MANT";

            var working = await subsystems.CommandAsync(
                SubsystemCommand.ChangeState("00", SubsystemCommand.Operating),
                cancellationToken);

            ok &= working.Status.Operational == "IDLE";
        }

        if (controlPrograms is not null)
        {
            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine("-- and sends a program the machine RUNS, which is stream 2 --");
            Console.WriteLine();

            // E5's own capability, nothing to do with E30, and it used to run only in this
            // sample's single-process mode. The equipment sample keeps its service programs in a
            // directory now, so it is worth driving over a socket as well - which is where the
            // interesting half shows: the program comes back after a restart and the results of a
            // run do not.
            //
            // The inquire is not optional: S2F3 carries no SPID, so the identifier a program is
            // filed under is the one granted here.
            var program = "PRINT 1"u8.ToArray();
            var loadGrant = await host.InquireServiceProgramAsync("LEAK-CHECK", program.Length, cancellationToken);

            Console.WriteLine($"   S2F1  -> GRANT={loadGrant}");
            ok &= loadGrant == GemGrant.Accepted;

            var stored = await host.SendServiceProgramAsync(program, cancellationToken);

            Console.WriteLine($"   S2F3  -> SPAACK={stored}");
            ok &= stored == GemServiceProgramAcknowledgement.Accepted;

            // And it runs, which is the whole difference from a recipe: S2F7 and S2F9 have no
            // stream 7 equivalent.
            ok &= await host.RunServiceProgramAsync("LEAK-CHECK", cancellationToken)
                == GemServiceProgramRunAcknowledgement.Accepted;

            // One item in whatever format the machine writes its results, and this host's to dispose.
            using (var results = await host.ReadServiceProgramResultsAsync("LEAK-CHECK", cancellationToken))
            {
                Console.WriteLine($"   S2F9  -> {results?.GetString() ?? "no results"}");
                ok &= results is not null;
            }

            Console.WriteLine($"   S2F11 -> {string.Join(", ", await host.ListServiceProgramsAsync(cancellationToken))}");

            ok &= (await host.ListServiceProgramsAsync(cancellationToken)).Contains("LEAK-CHECK");

            // A send with nothing granted behind it, which is refused because there is no SPID to
            // file it under. The grant above was consumed by the send above.
            ok &= await host.SendServiceProgramAsync("PRINT 2"u8.ToArray(), cancellationToken)
                == GemServiceProgramAcknowledgement.Error;

            Console.WriteLine();
            Console.WriteLine("-- and moves firmware, which is stream 8 --");
            Console.WriteLine();

            // Stream 8 is two questions: what is your boot program, and what is your executive program.
            // The bytes are only there while the reader runs, because a program can be sixteen megabytes
            // and this is the copy that arrived.
            var bootLength = 0;
            var executive = string.Empty;

            var hasBoot = await controlPrograms.Host.RequestBootProgramAsync(
                (program, _) =>
                {
                    bootLength = program.Length;

                    return ValueTask.CompletedTask;
                },
                cancellationToken);

            Console.WriteLine($"   S8F1   -> {(hasBoot ? $"{bootLength} byte(s) of boot program" : "no boot program")}");

            var hasExecutive = await controlPrograms.Host.RequestExecutiveProgramAsync(
                (program, _) =>
                {
                    executive = Encoding.ASCII.GetString(program.Span);

                    return ValueTask.CompletedTask;
                },
                cancellationToken);

            Console.WriteLine($"   S8F3   -> {(hasExecutive ? executive : "no executive program")}");
            ok &= hasBoot && bootLength == 6 && hasExecutive && executive == "etcher 1.4.2";

            if (controlPrograms.Machine is { } machine)
            {
                // New firmware goes the other way, and still by asking: no message sends a program that
                // nobody asked for. The host has no executive program, and the machine is told so.
                byte update = 0;

                var gotUpdate = await machine.RequestBootProgramAsync(
                    (program, _) =>
                    {
                        update = program.Span[^1];

                        return ValueTask.CompletedTask;
                    },
                    cancellationToken);

                var gotExecutive = await machine.RequestExecutiveProgramAsync(
                    static (_, _) => ValueTask.CompletedTask,
                    cancellationToken);

                Console.WriteLine($"   S8F1   <- the machine {(gotUpdate ? $"has a new boot program ending 0x{update:X2}" : "got nothing")}");
                Console.WriteLine($"   S8F3   <- and {(gotExecutive ? "an executive program" : "no executive program, because this host has none")}");
                ok &= gotUpdate && update == 0x02 && !gotExecutive;
            }
        }

        if (items is not null)
        {
            Console.WriteLine();
            Console.WriteLine("-- and moves files of any type and size either way, which is stream 21 --");
            Console.WriteLine();

            // Which types there are, and then which items of one. There is no message that lists both.
            var types = await items.Host.ListTypesAsync(cancellationToken);
            var programs = await items.Host.ListAsync(ItemType.UnformattedProcessProgram, cancellationToken);

            Console.WriteLine($"   S21F9  -> {string.Join(", ", types.Types)}");
            Console.WriteLine($"   S21F7  -> {string.Join(", ", programs.Items.Select(item => $"{item.Id} ({item.Length} bytes, version {item.Version})"))}");
            ok &= types.Types.Count == 2 && programs.Items.Any(static item => item.Id == "RECIPE-7");

            // Whole: one message has the item in it, and asking first is what says whether it will fit.
            var fetched = await items.Host.RequestAsync(ItemType.UnformattedProcessProgram, "RECIPE-7", cancellationToken);

            Console.WriteLine($"   S21F5  -> {fetched.Acknowledgement}: {fetched.Item?.Content.GetText().Split('\n')[0]}");
            ok &= fetched.IsAccepted;

            var program = new Item
            {
                Type = ItemType.UnformattedProcessProgram,
                Id = "RECIPE-8",
                Version = "2026122609000000",
                Content = ItemContent.FromText("STEP 1: vent\n"),
            };

            var mayBeSent = await items.Host.InquireAsync(program.Description, cancellationToken);
            var wasTaken = await items.Host.SendAsync(program, cancellationToken);

            Console.WriteLine($"   S21F1  -> {mayBeSent.Acknowledgement}, and S21F3 -> {wasTaken.Acknowledgement}");
            ok &= mayBeSent.IsAccepted && wasTaken.IsAccepted;

            // In parts: a message for each, so what one message has room for does not matter.
            var large = program with { Id = "RECIPE-LONG", Content = ItemContent.From(new byte[200_000]) };
            var inParts = await items.Host.SendInPartsAsync(large, cancellationToken);
            var returned = await items.Host.RequestInPartsAsync(ItemType.UnformattedProcessProgram, "RECIPE-LONG", cancellationToken);

            Console.WriteLine($"   S21F13 -> {inParts.Acknowledgement}, in parts with S21F17");
            Console.WriteLine($"   S21F15 -> {returned.Acknowledgement}, and back come {returned.Item?.Content}");
            ok &= inParts.IsAccepted && returned.Item?.Content.Length == 200_000;

            // The machine's manual can be read and not replaced, and the machine says so beforehand.
            foreach (var support in await items.Host.GetSupportAsync([], cancellationToken))
            {
                Console.WriteLine($"   S21F19 -> {support.Type}: {support.Messages}");
            }

            var refused = await items.Host.SendAsync(program with { Type = ItemType.GemDocumentation }, cancellationToken);

            Console.WriteLine($"   S21F3  -> {refused.Acknowledgement}: {refused.Error}");
            ok &= refused.Acknowledgement == ItemAcknowledgement.PermissionDenied;

            // A delete names what it could not do and does the rest.
            var deletion = await items.Host.DeleteAsync(
                ItemType.UnformattedProcessProgram,
                ["RECIPE-8", "RECIPE-LONG", "RECIPE-9"],
                cancellationToken);

            Console.WriteLine($"   S21F11 -> {deletion.Acknowledgement}, about {string.Join(", ", deletion.Failures.Select(static failure => failure.Id))} alone");
            ok &= deletion.Failures is [{ Id: "RECIPE-9", Acknowledgement: ItemAcknowledgement.UnknownItem }];

            // And the machine asks, which only the loopback can make it do.
            if (items.Machine is { } machine)
            {
                var log = await machine.SendInPartsAsync(
                    new Item { Type = HostLogType, Id = "2026-12-26", Content = ItemContent.FromText("41 wafers, no alarms") },
                    cancellationToken);
                var logs = await machine.ListAsync(HostLogType, cancellationToken);

                Console.WriteLine($"   S21F13 <- {log.Acknowledgement}, and S21F7 <- the host has {string.Join(", ", logs.Items.Select(static item => item.Id))}");
                ok &= log.IsAccepted && logs.Items.Count == 1;
            }
        }

        if (recipes is not null)
        {
            Console.WriteLine();
            Console.WriteLine("-- and moves recipes, which is stream 15 --");
            Console.WriteLine();

            var inquired = await recipes.Host.InquireAsync("PROD>ETCH-9>", 200, cancellationToken);

            Console.WriteLine($"   S15F1  -> RMGRNT={inquired}");
            ok &= inquired == RecipeGrant.Granted;

            // A recipe is a name, attributes and a body. The last part of its name is its identifier.
            var made = new Recipe
            {
                Specification = "PROD>ETCH-9>",
                Attributes = [new RecipeAttribute("Author", "night shift")],
                Body = RecipeBody.FromText("STEP 1: pump down\nSTEP 2: etch 55s\n"),
            };

            var downloaded = await recipes.Host.DownloadAsync(made, mayOverwrite: true, cancellationToken);

            Console.WriteLine($"   S15F27 -> {downloaded.Reply}, and the machine calls it {downloaded.RecipeId}");
            ok &= downloaded is { RecipeId: "ETCH-9", Reply.IsSuccessful: true };

            var again = await recipes.Host.DownloadAsync(made, mayOverwrite: false, cancellationToken);

            Console.WriteLine($"   S15F27 -> {again.Reply} when it may not overwrite");
            ok &= !again.Reply.IsSuccessful;

            // What makes a recipe valid is the machine's to say.
            var verified = await recipes.Host.VerifyAsync(new RecipeVerifyRequest { RecipeIds = ["ETCH-9"] }, cancellationToken);

            Console.WriteLine($"   S15F29 -> {verified.RecipeId}: {verified.Reply}");
            ok &= verified.Reply.IsSuccessful;

            // Selecting gives values to the recipe's variables. A recipe in use is not replaced.
            using (var seconds = SecsItem.U2(50))
            {
                var selected = await recipes.Host.SelectAsync(
                    "",
                    [new RecipeSelection { RecipeId = "ETCH-9", Parameters = [new RecipeParameter("EtchTime", seconds)] }],
                    cancellationToken);
                var inUse = await recipes.Host.DownloadAsync(made, mayOverwrite: true, cancellationToken);

                Console.WriteLine($"   S15F33 -> {selected}, and then S15F27 -> {inUse.Reply}");
                ok &= selected.IsSuccessful && !inUse.Reply.IsSuccessful;
            }

            var uploaded = await recipes.Host.UploadAsync("PROD>ETCH-9>", cancellationToken);

            Console.WriteLine($"   S15F31 -> {uploaded.Recipe}, with {uploaded.Recipe?.Attributes.Count} attribute(s)");
            ok &= uploaded.Recipe is { Attributes.Count: 1 } fetchedRecipe && fetchedRecipe.Body.GetText() == made.Body.GetText();

            await recipes.Host.RemoveAsync("", RecipeRemoval.Deselect, ["ETCH-9"], cancellationToken);
            var removed = await recipes.Host.RemoveAsync("", RecipeRemoval.Delete, ["ETCH-9", "ETCH-404"], cancellationToken);

            Console.WriteLine($"   S15F35 -> {removed}");
            ok &= removed is { Acknowledgement: RecipeAcknowledgement.PerformedWithErrors, Errors.Count: 1 };

            // One too large for a message goes by name. The machine reads it with stream 13 and says when it has it.
            RecipeVerifiedEventArgs? finished = null;

            recipes.Host.Verified += (_, args) => finished = args;

            var offered = await recipes.Host.OfferLargeAsync("PROD>ETCH-LONG>", mayOverwrite: true, cancellationToken);

            await WaitUntilAsync(() => finished is not null, "the machine to have the large recipe");

            Console.WriteLine($"   S15F49 -> {offered}, and S15F53 <- {finished!.RecipeId}: {finished.Reply}");
            ok &= offered == LargeRecipeAcknowledgement.WillBePerformed && finished.Reply.IsSuccessful;

            // And back: the machine puts it where stream 13 reads.
            var asked = await recipes.Host.RequestLargeAsync("PROD>ETCH-LONG>", cancellationToken);

            Console.WriteLine($"   S15F51 -> {asked}");
            ok &= asked == LargeRecipeAcknowledgement.Accepted;

            if (dataSets is not null)
            {
                var large = await dataSets.Host.ReceiveAsync("PROD>ETCH-LONG>", cancellationToken: cancellationToken);

                Console.WriteLine($"   S13F5  -> {large.DataSet?.Content.Length} bytes of it");
                ok &= large.DataSet?.Content.Length == 200_000;
            }

            await recipes.Host.RemoveAsync("", RecipeRemoval.Delete, ["ETCH-LONG"], cancellationToken);

            // And the machine tells of a change that nobody asked for, which only the loopback can make it do.
            if (recipes.Machine is { } machineEnd)
            {
                RecipeNotifiedEventArgs? told = null;

                recipes.Host.Notified += (_, args) => told = args;
                await machineEnd.NotifyAsync(
                    new RecipeNotification { Specification = "PROD>ETCH-7>", Change = RecipeChange.Updated },
                    cancellationToken);

                Console.WriteLine($"   S6F25  <- {told?.Notification.Specification}: {told?.Notification.Change}");
                ok &= told is { Notification.Change: RecipeChange.Updated };
            }
        }

        if (elements is not null && dataSets is not null)
        {
            Console.WriteLine();
            Console.WriteLine("-- and moves process definition elements, which is stream 19 --");
            Console.WriteLine();

            // Which recipes has the machine, and since when?
            var recipesOnly = new PdeQuery
            {
                Conditions = [new PdeCondition(PdeAttribute.Type, PdeComparison.EqualTo, "recipe")],
                Attributes = [PdeAttribute.Name, PdeAttribute.CreateDate],
            };
            var directory = await elements.ListAsync(recipesOnly, cancellationToken);

            foreach (var one in directory.Elements)
            {
                Console.WriteLine($"   S19F1  -> {one.Uid}: {one.Find(PdeAttribute.Name)} of {one.Find(PdeAttribute.CreateDate)}");
            }

            ok &= directory.IsSuccessful && directory.Elements is [{ Uid: ElementLibrary.EtchUid }];

            // The answer names a container, and stream 13 reads it.
            var given = await elements.GetAsync([ElementLibrary.EtchUid, ElementLibrary.OxideUid], cancellationToken);
            var container = await dataSets.Host.ReceiveAsync(given.ContainerId!, cancellationToken: cancellationToken);
            var arrived = ElementLibrary.Unpack(container.DataSet!);

            Console.WriteLine($"   S19F7  -> {string.Join(", ", given.Outcomes.Select(static one => one.Status))}, and in the container is {arrived[0].Name}: {arrived[0].Body}");
            ok &= arrived is [{ Uid: ElementLibrary.EtchUid }] && given.Outcomes[1].Status == PdeGetStatus.NotFound;

            await elements.ReportAsync(
                new PdeContainerReport { ContainerId = given.ContainerId, Result = 0, Elements = [new PdeReceived(arrived[0].Uid)] },
                cancellationToken);

            // The other way: may it be sent, here it is, and what became of it.
            var tooLarge = await elements.RequestToSendAsync(ContainerId, 2_000_000, cancellationToken);
            var permission = await elements.RequestToSendAsync(ContainerId, 400, cancellationToken);

            Console.WriteLine($"   S19F9  -> {tooLarge.Status} for a large one, {permission.Status} for this one");
            ok &= tooLarge.Status == PdePermissionStatus.ContainerTooLarge && permission.IsGranted;

            PdeContainerReport? report = null;

            elements.Reported += (_, args) => report = args.Report;
            await elements.SendAsync(ContainerId, cancellationToken);
            await WaitUntilAsync(() => report is not null, "the machine to have the container");

            Console.WriteLine($"   S19F13 <- {string.Join(", ", report!.Elements.Select(static one => one.Status))}");
            ok &= report is { ContainerId: ContainerId, Elements: [{ Status: PdeSendStatus.Taken }, { Status: PdeSendStatus.CannotOverwrite }] };

            // The new recipe refers to a group of steps. Which of them will the machine take, and is all well?
            var resolution = await elements.ResolveAsync(ElementLibrary.OxideUid, cancellationToken: cancellationToken);
            var verified = await elements.VerifyAsync(
                new PdeVerifyRequest { Target = ElementLibrary.OxideUid, InputMap = resolution.Map },
                cancellationToken);

            Console.WriteLine($"   S19F15 -> {resolution.Map[0].Reference} is {resolution.Map[0].Resolution}");
            Console.WriteLine($"   S19F17 -> verified: {verified.IsSuccessful}");
            ok &= resolution.Map is [{ Resolution: ElementLibrary.PumpDownUid }] && verified.IsSuccessful;

            var deleted = await elements.DeleteAsync([ElementLibrary.OxideUid, ElementLibrary.EtchUid], cancellationToken);

            Console.WriteLine($"   S19F3  -> {string.Join(", ", deleted.Select(static one => one.Status))}");
            ok &= deleted is [{ Status: PdeDeleteStatus.Deleted }, { Status: PdeDeleteStatus.Locked }];
        }

        if (objects is not null)
        {
            Console.WriteLine();
            Console.WriteLine("-- and reads the machine as objects with attributes --");
            Console.WriteLine();

            // Stream 14 asks nothing about who is the host: either end may ask, and this end has
            // no objects of its own, so it only asks. The object types are the machine's own -
            // E5 does not restrict them, and a chamber with attributes is the stream used for
            // what it is.
            var types = await objects.GetObjectTypesAsync(cancellationToken: cancellationToken);

            Console.WriteLine($"   S14F5  -> {(types.Names.Count == 0 ? "no object types" : string.Join(", ", types.Names))}");
            ok &= types.Status.IsSuccessful && types.Names.Count > 0;

            // What each type is made of, for every type at once: an empty list asks for all of them.
            var names = await objects.GetAttributeNamesAsync(cancellationToken: cancellationToken);

            foreach (var type in names.Lists)
            {
                Console.WriteLine($"   S14F7  -> {type.Owner}: {string.Join(", ", type.Names)}");
            }

            ok &= names.Lists.Count == types.Names.Count;

            foreach (var type in types.Names)
            {
                var instances = (await objects.GetObjectIdsAsync(type, cancellationToken: cancellationToken)).Names;

                // Two per type is enough to show the shape. This machine has twenty-six substrate
                // locations once the carrier is mapped, and a sample that printed them all would
                // bury everything after it.
                if (instances.Count > 0)
                {
                    Console.WriteLine(
                        $"   S14F1  -> {type}: {string.Join(", ", instances.Take(2))}"
                        + (instances.Count > 2 ? $" and {instances.Count - 2} more" : string.Empty));
                }
            }

            // One attribute, read and then written. ATTRDATA has no format of its own, so what
            // comes back is whatever the machine put there - here a float, printed as one.
            await objects.GetAttributesAsync(
                ChamberType,
                ChamberObject,
                ["Setpoint"],
                values => Console.WriteLine($"   S14F1  -> {Describe(values)}"),
                cancellationToken);

            // The same with one that is not there. What there is comes back, and the errors say what
            // there is not: a code and a sentence for each.
            var some = await objects.GetAttributesAsync(
                new ObjectAttributeRequest
                {
                    ObjectType = ChamberType,
                    ObjectIds = [ChamberObject, "CHAMBER-NONE"],
                    Attributes = ["Setpoint", "Colour"],
                },
                values => ok &= values.Count == 1,
                cancellationToken);

            Console.WriteLine($"   S14F1  -> OBJACK={some.Acknowledgement}: {string.Join("; ", some.Errors)}");
            ok &= !some.IsSuccessful && some.Errors.Count == 2;

            // Only the objects whose attribute stands to a value the way the host says. The relation is
            // said of the value sent: nought is less than the setpoint.
            using (var zero = SecsItem.F8(0d))
            {
                var above = await objects.GetObjectIdsAsync(
                    ChamberType,
                    [new ObjectQualifier { Name = "Setpoint", Relation = ObjectAttributeRelation.ValueIsLess, Value = zero }],
                    cancellationToken);

                Console.WriteLine($"   S14F1  -> {above.Names.Count} chamber(s) with a setpoint above nought");
                ok &= above.Names.Contains(ChamberObject);
            }

            // Stream 1's one row of E39, which is one row of values an object and no names.
            var errors = await objects.GetAttributeDataAsync(
                ChamberType,
                [ChamberObject],
                ["Pressure", "Setpoint"],
                rows => Console.WriteLine($"   S1F19  -> {rows.Count} row(s) of {rows[0].Count}"),
                cancellationToken);

            ok &= errors.Count == 0;

            // The reply to a set says what the attribute is now, so there is nothing to read again.
            var after = string.Empty;
            var status = await objects.SetAttributesAsync(
                new ObjectAttributeWrite
                {
                    ObjectType = ChamberType,
                    ObjectIds = [ChamberObject],
                    Attributes = [new ObjectAttribute { Name = "Setpoint", Value = SecsItem.F8(1_000d) }],
                },
                values => after = Describe(values[0]),
                cancellationToken);

            Console.WriteLine($"   S14F3  -> OBJACK={status.Acknowledgement}, {after}");
            ok &= status.IsSuccessful && after.Contains("1000", StringComparison.Ordinal);
        }

        if (enhanced is not null)
        {
            Console.WriteLine();
            Console.WriteLine("-- and commands one chamber rather than the machine: S2F49 --");
            Console.WriteLine();

            // A command addressed to a chamber. HCACK 4 is a success - the recipe will be selected
            // and the machine will say so with an event - which is why IsAccepted exists.
            var selected = await enhanced.CommandAsync(
                SecondChamber,
                "PP-SELECT",
                [ObjectParameter.Of("PPID", StartedProgram)],
                dataId: 1,
                cancellationToken);

            Console.WriteLine(
                $"   S2F49  -> PP-SELECT on {SecondChamber}: HCACK={selected.Acknowledgement}"
                + $" ({(selected.IsAccepted ? "accepted" : "refused")})");
            ok &= selected.IsAccepted;

            // And the code the catalogue kept for this stream and this stream only. Nothing in GEM
            // can return HCACK 6: S2F41 commands the equipment, and there is only one of those.
            var nowhere = await enhanced.CommandAsync("PM9", "PP-SELECT", cancellationToken: cancellationToken);

            Console.WriteLine($"   S2F49  -> the same command to PM9: HCACK={nowhere.Acknowledgement}");
            ok &= nowhere.Acknowledgement == EnhancedCommandAcknowledgement.NoSuchObject;

            // A program the chamber does not hold. The refusal names the parameter, and a CEPACK
            // this end cannot read would still keep its entry - as Error, the first reserved code.
            var unknown = await enhanced.CommandAsync(
                SecondChamber,
                "PP-SELECT",
                [ObjectParameter.Of("PPID", "RECIPE-404")],
                dataId: 2,
                cancellationToken);

            Console.WriteLine(
                $"   S2F49  -> PP-SELECT RECIPE-404 on {SecondChamber}: HCACK={unknown.Acknowledgement}, refused "
                + string.Join(", ", unknown.Parameters.Select(p => $"{p.Name}={p.Acknowledgement}")));
            ok &= unknown.Acknowledgement == EnhancedCommandAcknowledgement.InvalidParameter
                && unknown.Parameters is [{ Name: "PPID", Acknowledgement: EnhancedParameterAcknowledgement.IllegalValue }];

        }

        if (flow is not null)
        {
            Console.WriteLine();
            Console.WriteLine("-- and a carrier turns up that only the host can vouch for --");
            Console.WriteLine();

            // The machine's own doings. In this mode the machine is in the same process, so the
            // sample drives its state machines the way a load port sensor and an identifier reader
            // would.
            var machine = flow.Machine;

            // E87 numbers its transitions, and a machine usually has a collection event for each. The
            // host's answers move the machine from the link's thread, hence the lock-free queue.
            var transitions = new System.Collections.Concurrent.ConcurrentQueue<string>();
            void OnCarrier(object? sender, CarrierStateChangedEventArgs args)
                => transitions.Enqueue(args.Reason is { } reason ? $"{(int)args.Transition} {reason}" : $"{(int)args.Transition}");
            void OnPort(object? sender, PortStateChangedEventArgs args)
                => transitions.Enqueue($"port {string.Join('+', args.Transitions)}");

            machine.CarrierStateChanged += OnCarrier;
            machine.PortStateChanged += OnPort;

            // The vehicle comes, cannot put it down, and comes again.
            machine.SetTransferState(1, PortTransferState.ReadyToLoad);
            machine.BeginTransfer(1);
            machine.FailTransfer(1);
            machine.BeginTransfer(1);
            machine.PlaceCarrier(1);

            // The label was read and nobody had announced this carrier, so E87 leaves it waiting
            // rather than guessing.
            machine.ReadCarrierId(1, CarrierName);

            var carrier = machine.FindCarrier(CarrierName);

            Console.WriteLine($"   [machine] {CarrierName} on port 1: identifier {carrier?.IdStatus}, slot map {carrier?.SlotMapStatus}");
            ok &= carrier?.IdStatus == CarrierIdStatus.WaitingForHost;

            // Which the machine refuses to work on, and says why.
            var tooEarly = machine.BeginAccess(CarrierName);

            Console.WriteLine($"   [machine] access refused: {tooEarly}");
            ok &= !tooEarly.IsAccepted;

            // So the host decides, and says what is in the carrier while it is at it.
            var contents = new CarrierProperties
            {
                SlotMap = SlotMap,
                ContentMap =
                [
                    .. SlotMap.Select(static (state, index) => state is CarrierSlotState.Empty
                        ? new CarrierContent(string.Empty, string.Empty)
                        : new CarrierContent("LOT-7", $"WAFER-{index + 1:00}")),
                ],
                Usage = "PRODUCT",
            };

            var proceed = await flow.Host.ProceedWithCarrierAsync(
                CarrierName,
                properties: contents,
                cancellationToken: cancellationToken);

            Console.WriteLine($"   S3F17  -> ProceedWithCarrier CAACK={proceed.Acknowledgement}");
            ok &= proceed.IsAccepted;

            // The machine reads the slots, and because they are the ones the host gave there is
            // nothing left to ask.
            machine.ReadSlotMap(CarrierName, SlotMap);

            Console.WriteLine($"   [machine] slot map {carrier?.SlotMapStatus} without asking again");
            ok &= carrier?.SlotMapStatus == CarrierSlotMapStatus.SlotMapVerificationOk;

            Console.WriteLine($"   [machine] access {(machine.BeginAccess(CarrierName).IsAccepted ? "begun" : "still refused")}");
            ok &= machine.FindCarrier(CarrierName)?.AccessStatus == CarrierAccessStatus.InAccess;

            machine.CarrierStateChanged -= OnCarrier;
            machine.PortStateChanged -= OnPort;

            var walked = string.Join(", ", transitions);

            Console.WriteLine($"   [machine] E87's transitions: {walked}");
            ok &= walked == "port 8, port 6, port 10+5, port 6, 3, 12, 17, port 2, 8, 13, 18";

            // Proceeding again is refused, and the refusal names the states - which is what makes
            // CAACK 2 worth reading rather than guessing at.
            var again = await flow.Host.ProceedWithCarrierAsync(CarrierName, cancellationToken: cancellationToken);

            Console.WriteLine($"   S3F17  -> again: CAACK={again}");
            ok &= again.Acknowledgement == CarrierAcknowledgement.CannotPerformNow;

            // One error a port, and the ports that did change are not listed. This one is blocked.
            var access = await flow.Host.ChangeAccessAsync(PortAccessMode.Auto, [], cancellationToken);

            Console.WriteLine($"   S3F27  -> automatic access for every port: CAACK={access.Acknowledgement}, {string.Join("; ", access.Errors)}");
            ok &= !access.IsAccepted && access.Errors.Single().PortId == 1;

            // The memory some carriers have. What is in it is the fab's.
            var tag = await flow.Host.ReadTagAsync(
                new CarrierTagRequest { LocationId = "LP1", CarrierSpecification = $"Carrier:{CarrierName}" },
                cancellationToken);

            Console.WriteLine($"   S3F29  -> the tag of {CarrierName} says '{tag.Data}'");
            ok &= tag.Result.IsAccepted;

            // And what the carrier is now, which a host reads over stream 14.
            if (objects is not null)
            {
                await objects.GetAttributesAsync(
                    CarrierObjectProvider.CarrierType,
                    CarrierName,
                    ["SlotMap", "SubstrateCount", "CarrierAccessingStatus", "LocationID"],
                    values =>
                    {
                        var slots = values.Attributes[0].Value;
                        var count = values.Attributes[1].Value.FirstValueOrDefault<byte>();
                        var status = (CarrierAccessStatus)values.Attributes[2].Value.FirstValueOrDefault<byte>();

                        Console.WriteLine(
                            $"   S14F1  -> {CarrierName}: {slots.Count} slots, {count} substrates, {status}, "
                            + $"at {values.Attributes[3].Value.GetString()}");

                        ok &= slots.Count == 25 && count == 23 && status == CarrierAccessStatus.InAccess;
                    },
                    cancellationToken);
            }

            // A second carrier, which the host announces and the machine finds in its buffer. Having it
            // brought out is a promise and not a fact: CAACK 4, and it waits its turn.
            ok &= (await flow.Host.NotifyAsync(StoredCarrier, cancellationToken: cancellationToken)).IsAccepted;
            ok &= machine.StoreCarrier(BufferLocation, StoredCarrier).IsAccepted;

            var carrierOut = await flow.Host.CarrierOutAsync(StoredCarrier, cancellationToken: cancellationToken);

            Console.WriteLine(
                $"   S3F17  -> CarrierOut {StoredCarrier} from {BufferLocation}: CAACK={carrierOut.Acknowledgement}, "
                + $"{machine.CarrierOutQueue.Count} waiting");
            ok &= carrierOut.Acknowledgement == CarrierAcknowledgement.WillBePerformed
                && machine.CarrierOutQueue.Count == 1;

            // Where each carrier is, as the status variable that E87 names for it. With GEM it is one line of
            // the model: AddStatusVariable(vid, "CarrierLocationMatrix", variables.CarrierLocationMatrix).
            using (var matrix = new CarrierVariables(machine).CarrierLocationMatrix())
            {
                List<string> places = [];

                foreach (var place in matrix.Items)
                {
                    places.Add($"{place[0].GetString()} has {(place[1].Count == 0 ? "nothing" : place[1].GetString())}");
                }

                Console.WriteLine($"   [machine] CarrierLocationMatrix: {string.Join(", ", places)}");
                ok &= places.Contains($"{BufferLocation} has {StoredCarrier}") && places.Any(static one => one.EndsWith(CarrierName, StringComparison.Ordinal));
            }

            var cancelled = await flow.Host.CancelAllCarrierOutAsync(cancellationToken);

            Console.WriteLine($"   S3F19  -> all of them taken back: CAACK={cancelled.Acknowledgement}, {machine.CarrierOutQueue.Count} waiting");
            ok &= cancelled.IsAccepted && machine.CarrierOutQueue.Count == 0;

            Console.WriteLine();
            Console.WriteLine("-- and the wafers inside it, one at a time --");
            Console.WriteLine();

            // What a mapped carrier turns into: one substrate per occupied slot, each at the slot
            // it came out of. This sample wrote that loop by hand twice; it is the bridge's now,
            // and it ran back when the host agreed the slot map - which is the moment a wafer
            // becomes something to track.
            var substrates = flow.Substrates;
            var loaded = flow.Bridge.SubstratesOf(CarrierName).Count;

            Console.WriteLine($"   [machine] {loaded} substrates from the slot map, all AtSource and NeedsProcessing");
            Console.WriteLine($"   [machine] {substrates.Locations.Count} locations: the chuck and one per occupied slot");
            ok &= loaded == 23 && substrates.Substrates.Count == 23;

            // The two empty slots are the two that are not there, and nobody declared a location
            // for them either: a slot with no wafer needs none.
            ok &= substrates.FindSubstrate($"{CarrierName}-13") is null
                && substrates.FindLocation(SlotLocation(13)) is null;

            if (objects is not null)
            {
                Console.WriteLine();
                Console.WriteLine("-- the host asks for the lot to run: E94 --");
                Console.WriteLine();

                // A control job is *created* rather than commanded into being: an object, whose attributes
                // say what it is for. The process job it names is created further down; the two may arrive in
                // either order. What goes wrong, which this machine numbers 4, goes to a carrier of its own.
                var queued = await objects.CreateAsync(
                    "ControlJob",
                    [
                        new ObjectAttribute { Name = "ObjID", Value = SecsItem.A(JobName) },
                        new ObjectAttribute { Name = "CarrierInputSpec", Value = SecsItem.L(SecsItem.A(CarrierName)) },
                        new ObjectAttribute
                        {
                            Name = "ProcessingCtrlSpec",
                            Value = SecsItem.L(SecsItem.L(SecsItem.A(ProcessJobName), SecsItem.L(), SecsItem.L())),
                        },
                        new ObjectAttribute { Name = "PauseEvent", Value = SecsItem.L(SecsItem.U4(PressureLimitEvent)) },
                        new ObjectAttribute
                        {
                            Name = "MtrlOutByStatus",
                            Value = SecsItem.L(SecsItem.L(SecsItem.U1(4), SecsItem.L(SecsItem.A("REJECTS"), SecsItem.L(SecsItem.U1(1), SecsItem.U1(2))))),
                        },
                    ],
                    cancellationToken: cancellationToken);

                Console.WriteLine($"   S14F9  -> OBJACK={queued.Status.Acknowledgement}, the machine calls it {queued.ObjectSpecification}");
                ok &= flow.Jobs.Find(JobName) is
                {
                    Processing: [{ ProcessJobId: ProcessJobName }],
                    MaterialOutputByStatus: [{ MaterialStatus: 4, Destination.CarrierId: "REJECTS" }],
                    ProcessOrder: ControlJobProcessOrder.List,
                };
                ok &= queued.Status.IsSuccessful && queued.ObjectSpecification == ObjectName.Format(new ObjectName("ControlJob", JobName));

                // The machine takes up the next job in its queue by itself. A host that wants another one
                // first has a command for that, which moves it to the head of the queue.
                ok &= flow.Jobs.Select(JobName).IsAccepted;

                // Then the one transition no host command can stand in for: the carriers are
                // in and the wafers are mapped. The E87-E94 join is what decides that, and this
                // is the one case it cannot see for itself - this lot's carrier arrived long
                // before anybody asked for the lot, so there is no carrier transition left to
                // notice. Hence the call, which is quiet when the material is not there and so
                // needs no condition around it. The section at the end shows the other order,
                // where nobody calls anything.
                ok &= flow.CarrierJobs.Ready(JobName).IsAccepted;

                // Not that the join was guessing: it found the carrier, at its port, with both
                // verifications agreed - and this job starts itself because nobody asked for a
                // host-initiated one, which is the only thing StartMethod decides.
                ok &= flow.CarrierJobs.Check(JobName).Count == 1;

                await objects.GetAttributesAsync(
                    "ControlJob",
                    JobName,
                    ["State", "Completion", "StartMethod", "ProcessOrderMgmt", "ProcessingCtrlSpec"],
                    values => Console.WriteLine($"   S14F1  -> {Describe(values)}"),
                    cancellationToken);

                ok &= flow.Jobs.Find(JobName)?.State == ControlJobState.Executing;

                // A command the state machine will not have, and the answer says which state refused it.
                var late = await flow.JobHost.CommandAsync(
                    JobName,
                    ControlJobCommand.Start,
                    cancellationToken: cancellationToken);

                Console.WriteLine($"   S16F27 -> Start {late.Error}");
                ok &= !late.IsAccepted && late.Error?.Code == ServiceErrorCodes.CommandNotValidForState;

                // What a job is for can be changed while it does not run. This one runs, until it is paused.
                ObjectAttribute[] plan = [new ObjectAttribute { Name = "DataCollectionPlan", Value = SecsItem.A("LOT-TRACE") }];
                var tooLate = await objects.SetAttributesAsync("ControlJob", JobName, plan, cancellationToken);
                var held = await flow.JobHost.CommandAsync(JobName, ControlJobCommand.Pause, cancellationToken: cancellationToken);
                var planned = await objects.SetAttributesAsync("ControlJob", JobName, plan, cancellationToken);

                Console.WriteLine($"   S14F3  -> {tooLate.Errors.FirstOrDefault()}");
                Console.WriteLine($"   S14F3  -> OBJACK={planned.Acknowledgement} once it is paused, and its plan is {flow.Jobs.Find(JobName)?.DataCollectionPlan}");
                ok &= tooLate.Errors is [{ Code: ServiceErrorCodes.CommandNotValidForState }]
                    && planned.IsSuccessful
                    && flow.Jobs.Find(JobName) is { DataCollectionPlan: "LOT-TRACE" };

                var freed = await flow.JobHost.CommandAsync(JobName, ControlJobCommand.Resume, cancellationToken: cancellationToken);

                Console.WriteLine($"   S16F27 -> Pause and Resume, and it is {flow.Jobs.Find(JobName)?.State}");
                ok &= held.IsAccepted && freed.IsAccepted;

                // The host named an event as well, and the lot stops at it by itself. Whether that host wants
                // to be told of the event is another matter, and here it does not.
                if (equipment is not null)
                {
                    await equipment.TriggerEventAsync(PressureLimitEvent, cancellationToken);

                    Console.WriteLine($"   [machine] event {PressureLimitEvent} happened, and {JobName} is {flow.Jobs.Find(JobName)?.State}");
                    ok &= flow.Jobs.Find(JobName)?.State == ControlJobState.Paused && flow.Jobs.Resume(JobName).IsAccepted;
                }

                Console.WriteLine();
                Console.WriteLine("-- and one piece of that lot becomes a process job: E40 --");
                Console.WriteLine();

                // Everything the job is goes in one message: the recipe, the slot, and that it is to wait
                // for a host rather than start itself.
                var queuedJob = await flow.ProcessHost.CreateAsync(
                    new ProcessJobDefinition
                    {
                        ProcessJobId = ProcessJobName,
                        RecipeId = StartedProgram,
                        Material = ProcessJobMaterial.InCarriers(new ProcessJobCarrier(CarrierName, [3])),
                        StartsAutomatically = false,
                    },
                    cancellationToken);

                Console.WriteLine($"   S16F11 -> accepted={queuedJob.IsAccepted}, {ProcessJobName} is queued for {flow.Processes.Find(ProcessJobName)?.Material}");
                ok &= queuedJob.IsAccepted;

                // And it is an object as well, so what it was given can be read back - and only read: what a
                // host may change of a process job has a message on stream 16.
                await objects.GetAttributesAsync(
                    ProcessJobObjectProvider.ProcessJobType,
                    ProcessJobName,
                    ["PRJobState", "RecID", "PRMtlNameList", "PRProcessStart"],
                    values => Console.WriteLine($"   S14F1  -> {Describe(values)}"),
                    cancellationToken);

                // The machine takes the job up and gets it ready. Each of these sends an S16F7
                // of its own, which is why the queue of reports below has more than one line.
                ok &= flow.Processes.BeginSetup(ProcessJobName).IsAccepted;
                ok &= flow.Processes.SetupComplete(ProcessJobName).IsAccepted;
                ok &= flow.Processes.Find(ProcessJobName)?.State == ProcessJobState.WaitingForStart;

                var started = await flow.ProcessHost.CommandAsync(
                    ProcessJobName,
                    ProcessJobCommands.Start,
                    cancellationToken: cancellationToken);

                Console.WriteLine($"   S16F5  -> START accepted={started.IsAccepted}");
                ok &= started.IsAccepted;

                // A command this machine has never heard of is a different answer from one it cannot do
                // yet.
                var nonsense = await flow.ProcessHost.CommandAsync(ProcessJobName, "TELEPORT", cancellationToken: cancellationToken);

                Console.WriteLine($"   S16F5  -> TELEPORT {nonsense.Errors[0]}");
                ok &= nonsense.Errors[0].Code == ServiceErrorCodes.InvalidCommand;
            }

            // One wafer through, with the gate E90 exists for shown on the way.
            var early = substrates.BeginProcessing(Wafer);

            Console.WriteLine($"   [machine] work refused: {early.Reason}");
            ok &= !early.IsAccepted;

            substrates.Describe(Wafer, lotId: StartedLot, kind: SubstrateKind.Wafer);

            // E90 numbers its transitions, and a machine usually has a collection event for each.
            List<int> waferNumbers = [];
            EventHandler<SubstrateStateChangedEventArgs> countingWafers = (_, change) => waferNumbers.Add((int)change.Transition);

            substrates.SubstrateStateChanged += countingWafers;

            ok &= substrates.MoveTo(Wafer, ChuckLocation).IsAccepted;
            ok &= substrates.BeginProcessing(Wafer).IsAccepted;

            if (objects is not null)
            {
                await objects.GetAttributesAsync(
                    "Substrate",
                    Wafer,
                    ["SubstState", "SubstProcState", "SubstLocID", "SubstType", "LotID"],
                    values => Console.WriteLine($"   S14F1  -> {Describe(values)}"),
                    cancellationToken);
            }

            ok &= substrates.EndProcessing(Wafer, SubstrateProcessingState.Processed).IsAccepted;
            ok &= substrates.MoveTo(Wafer, SlotLocation(3)).IsAccepted;

            if (objects is not null)
            {
                await objects.GetAttributesAsync(
                    "Substrate",
                    Wafer,
                    ["SubstState", "SubstProcState", "SubstHistory"],
                    values => Console.WriteLine($"   S14F1  -> {Describe(values)}"),
                    cancellationToken);
            }

            var wafer = substrates.FindSubstrate(Wafer);

            // AtDestination, and in the slot it came out of: it is back with its work over. Put back
            // with nothing done it would be AtSource, and still to do.
            substrates.SubstrateStateChanged -= countingWafers;
            Console.WriteLine($"   [machine] {Wafer} went through E90's transitions {string.Join(", ", waferNumbers)}");
            ok &= wafer?.ProcessingState == SubstrateProcessingState.Processed
                && wafer.TransportState == SubstrateTransportState.AtDestination
                && waferNumbers.SequenceEqual([2, 11, 12, 5])
                && wafer.History.Select(static visit => visit.LocationId).SequenceEqual([SlotLocation(3), ChuckLocation, SlotLocation(3)])
                && wafer.History[^1].TimeOut is null;

            if (objects is not null)
            {
                Console.WriteLine();
                Console.WriteLine("-- the wafer is done, so the process job is --");
                Console.WriteLine();

                // The machine's own ending, as against the three a host can ask for. It is also the
                // fourth S16F7 this job has produced: its processing is complete, and the job itself is
                // when the machine lets go of it, which is the fifth.
                ok &= flow.Processes.MaterialProcessed(ProcessJobName).IsAccepted;

                var finished = await flow.ProcessHost.ListAsync(cancellationToken);
                var space = await flow.ProcessHost.GetSpaceAsync(cancellationToken);

                Console.WriteLine($"   S16F19 -> {string.Join(", ", finished.Select(job => $"{job.ProcessJobId} is {job.State}"))}");
                Console.WriteLine($"   S16F21 -> room for {space} more");
                ok &= finished is [{ State: ProcessJobState.ProcessComplete }] && space == 3;

                // Dequeuing is for a job that has not started, and a host is told so. Forgetting one that
                // is over is the machine's own affair.
                var overdue = await flow.ProcessHost.DequeueAsync([ProcessJobName], cancellationToken);

                Console.WriteLine($"   S16F17 -> {string.Join(", ", overdue.Errors)}");
                ok &= !overdue.IsAccepted && flow.Processes.Remove(ProcessJobName).IsAccepted && flow.Processes.Jobs.Count == 0;

                Console.WriteLine();
                Console.WriteLine("-- and a second job that somebody stops part way --");
                Console.WriteLine();

                // Two more wafers out of the same carrier, so there is something to half-run. The
                // interesting state is a lot where one wafer is on the chuck and one is not.
                const string Stopped = "PJ-2";
                var pair = new[] { $"{CarrierName}-05", $"{CarrierName}-06" };

                // E40 numbers its transitions, and a machine usually has a collection event for each.
                List<int> numbers = [];
                EventHandler<ProcessJobStateChangedEventArgs> counting = (_, change) => numbers.Add((int)change.Transition);

                flow.Processes.JobStateChanged += counting;

                ok &= (await flow.ProcessHost.CreateAsync(
                    new ProcessJobDefinition
                    {
                        ProcessJobId = Stopped,
                        RecipeId = StartedProgram,
                        Material = ProcessJobMaterial.Substrates(pair),
                    },
                    cancellationToken)).IsAccepted;

                ok &= flow.Processes.BeginSetup(Stopped).IsAccepted;

                // Held while its recipe goes down, and let go again: it is still being set up.
                ok &= (await flow.ProcessHost.CommandAsync(Stopped, ProcessJobCommands.Pause, cancellationToken: cancellationToken)).IsAccepted
                    && flow.Processes.PauseComplete(Stopped).IsAccepted
                    && (await flow.ProcessHost.CommandAsync(Stopped, ProcessJobCommands.Resume, cancellationToken: cancellationToken)).IsAccepted;
                Console.WriteLine($"   S16F5  -> PAUSE and RESUME, and the job is {flow.Processes.Find(Stopped)?.State} again");
                ok &= flow.Processes.Find(Stopped)?.State == ProcessJobState.SettingUp;

                ok &= flow.Processes.SetupComplete(Stopped).IsAccepted
                    && substrates.MoveTo(pair[0], ChuckLocation).IsAccepted
                    && substrates.BeginProcessing(pair[0]).IsAccepted;

                Console.WriteLine($"   [machine] {pair[0]} is {substrates.FindSubstrate(pair[0])?.ProcessingState}, {pair[1]} is {substrates.FindSubstrate(pair[1])?.ProcessingState}");

                var halted = await flow.ProcessHost.CommandAsync(Stopped, ProcessJobCommands.Stop, cancellationToken: cancellationToken);

                Console.WriteLine($"   S16F5  -> STOP accepted={halted.IsAccepted}, and the job is {flow.Processes.Find(Stopped)?.State}");
                ok &= halted.IsAccepted;

                ok &= flow.Processes.StopComplete(Stopped).IsAccepted;

                // The join E40 and E90 do not make themselves: the wafer that was being worked on
                // ends the way the job ended, and the one nobody got to is skipped. Without the
                // bridge both would sit as they were for ever, because E90 will not let anything
                // move them once the job is over.
                Console.WriteLine($"   [machine] {pair[0]} is now {substrates.FindSubstrate(pair[0])?.ProcessingState}, {pair[1]} is {substrates.FindSubstrate(pair[1])?.ProcessingState}");

                ok &= substrates.FindSubstrate(pair[0])?.ProcessingState == SubstrateProcessingState.Stopped
                    && substrates.FindSubstrate(pair[1])?.ProcessingState == SubstrateProcessingState.Skipped;

                // What was stopped half way came out wrong, and this machine numbers that 4. The host
                // said where such a wafer goes when it asked for the lot, so it is only the number here.
                var graded = flow.LotWafers.Grade(JobName, pair[0], 4);

                Console.WriteLine($"   [machine] {pair[0]} came out as 4, and goes to {string.Join(", ", graded.Destinations.Values)}");
                ok &= graded.Destinations.TryGetValue(pair[0], out var reject)
                    && reject == SlotLocation(1, "REJECTS")
                    && substrates.MoveTo(pair[0], reject).IsAccepted
                    && substrates.FindSubstrate(pair[0])?.TransportState == SubstrateTransportState.AtDestination;

                ok &= flow.Processes.Remove(Stopped).IsAccepted;
                flow.Processes.JobStateChanged -= counting;

                Console.WriteLine($"   [machine] {Stopped} went through E40's transitions {string.Join(", ", numbers)}");
                ok &= numbers.SequenceEqual([1, 2, 8, 9, 10, 4, 11, 17, 7]);

                // Eight milestones, each a transaction of its own rather than a collection event somebody
                // had to define: five for the first job, and setup, processing and complete for the second,
                // which did not wait to be started. Stopping is not one, and the last says it was stopped.
                await WaitUntilAsync(() => ProcessReports.Count >= 8, "the machine's eight S16F7 alerts to arrive");

                while (ProcessReports.TryDequeue(out var line))
                {
                    Console.WriteLine($"   {line}");
                }

                Console.WriteLine();
                Console.WriteLine("-- the lot is done, so the control job is --");
                Console.WriteLine();

                // The machine's own ending, as against the three a host can ask for: every piece
                // of material was dealt with. A host reads which one it was.
                ok &= flow.Jobs.MaterialFinished(JobName).IsAccepted;

                await objects.GetAttributesAsync(
                    "ControlJob",
                    JobName,
                    ["State", "Completion"],
                    values => Console.WriteLine($"   S14F1  -> {Describe(values)}"),
                    cancellationToken);

                // And only now can it be forgotten: deleting a live job would leave its material
                // with nothing accounting for it.
                var gone = await objects.DeleteAsync(ObjectName.Format(new ObjectName("ControlJob", JobName)), cancellationToken: cancellationToken);

                Console.WriteLine($"   S14F11 -> OBJACK={gone.Acknowledgement}, {flow.Jobs.Jobs.Count} job(s) left on the machine");
                ok &= gone.IsSuccessful && flow.Jobs.Jobs.Count == 0;

                // A monitor wafer somebody put in by hand: the host knows what it is, and the machine does
                // not. The second time the name is taken, and at the end it has been taken out again.
                const string Monitor = "MONITOR-1";

                // A robot goes in and out of the load lock all day, and this host does not want to hear of it.
                var silenced = await objects.SetAttributesAsync(
                    "SubstLoc",
                    LoadLockLocation,
                    [new ObjectAttribute { Name = "DisableEvents", Value = SecsItem.Boolean(true) }],
                    cancellationToken);

                Console.WriteLine($"   S14F3  -> OBJACK={silenced.Acknowledgement}, {LoadLockLocation} is silent={substrates.FindLocation(LoadLockLocation)?.AreEventsDisabled}");
                ok &= silenced.IsSuccessful && substrates.FindLocation(LoadLockLocation) is { AreEventsDisabled: true };

                ValueTask<ObjectCreateReply> RegisterAsync() => objects.CreateAsync(
                    "Substrate",
                    [
                        new ObjectAttribute { Name = "ObjID", Value = SecsItem.A(Monitor) },
                        new ObjectAttribute { Name = "SubstLocID", Value = SecsItem.A(LoadLockLocation) },
                        new ObjectAttribute { Name = "SubstUsage", Value = SecsItem.U1((byte)SubstrateUsage.Test) },
                    ],
                    cancellationToken: cancellationToken);

                var registered = await RegisterAsync();
                var twice = await RegisterAsync();
                var monitor = substrates.FindSubstrate(Monitor);

                Console.WriteLine($"   S14F9  -> {Monitor} registered={registered.Status.IsSuccessful}, at {monitor?.LocationId} and {monitor?.TransportState}; again={twice.Status.IsSuccessful}");

                // The reader sees another name than the host gave, so the wafer waits for the host to say.
                // How a host does is the application's: E90 has the service, and no message anybody prints.
                ok &= substrates.ReportId(Monitor, "MONITOR-7").IsAccepted;

                var misread = monitor?.IdState;

                ok &= substrates.Proceed(Monitor).IsAccepted;
                Console.WriteLine($"   [machine] read {monitor?.AcquiredId} off {Monitor}: {misread}, and the host said go on: {monitor?.IdState}");
                ok &= misread is SubstrateIdState.WaitingForHost && monitor?.IdState is SubstrateIdState.Confirmed;

                // Into a boat with four places. The host asks the boat who is in it, and the wafer where it is.
                flow.Substrates.AddBatchLocation("BOAT", 4);
                ok &= substrates.MoveTo(Monitor, "BOAT.2").IsAccepted;

                var inTheBoat = string.Empty;
                var isInTheBoat = await objects.GetAttributesAsync(
                    SubstrateObjectProvider.BatchLocationType,
                    "BOAT",
                    ["BatchSubstIDMap"],
                    values =>
                    {
                        var map = values.Attributes[0].Value;

                        inTheBoat = string.Join(", ", Enumerable.Range(0, map.Count).Select(place => $"'{map[place].GetString()}'"));
                    },
                    cancellationToken);

                await objects.GetAttributesAsync(
                    SubstrateObjectProvider.SubstrateType,
                    Monitor,
                    ["SubstLocID", "BatchLocID", "SubstPosInBatch"],
                    values => Console.WriteLine($"   S14F1  -> {Describe(values)}"),
                    cancellationToken);

                Console.WriteLine($"   S14F1  -> OBJACK={isInTheBoat.Acknowledgement}, BOAT holds {inTheBoat}");
                ok &= inTheBoat is "'', 'MONITOR-1', '', ''";

                // The host changes its mind: nothing is to be done with it, and it goes back to the load
                // lock. It cannot say that something has been done, because the machine knows better.
                async Task<(bool IsDone, string Why)> UpdateAsync(SubstrateProcessingState state)
                {
                    var answer = await objects.RequestServiceAsync(
                        SubstrateObjectProvider.UpdateRequest(
                            Monitor,
                            [
                                new ObjectAttribute { Name = "SubstType", Value = SecsItem.U1((byte)SubstrateKind.Wafer) },
                                new ObjectAttribute { Name = "SubstProcState", Value = SecsItem.U1((byte)state) },
                                new ObjectAttribute { Name = "SubstLocID", Value = SecsItem.A(LoadLockLocation) },
                            ]),
                        cancellationToken: cancellationToken);

                    return (answer.IsAccepted, string.Join(", ", answer.Errors));
                }

                var pretended = await UpdateAsync(SubstrateProcessingState.Processed);
                var whereItStayed = monitor?.LocationId;
                var skipped = await UpdateAsync(SubstrateProcessingState.Skipped);

                Console.WriteLine($"   S14F19 -> {pretended.Why}");
                Console.WriteLine($"   S14F19 -> done={skipped.IsDone}, {Monitor} is {monitor?.ProcessingState} at {monitor?.LocationId}");
                ok &= !pretended.IsDone
                    && whereItStayed is "BOAT.2"
                    && skipped.IsDone
                    && monitor is { ProcessingState: SubstrateProcessingState.Skipped, TransportState: SubstrateTransportState.AtDestination };

                // Only if it is the lot the host thinks it is, and it is not.
                var mistaken = await objects.DeleteAsync(
                    ObjectName.Format(new ObjectName("Substrate", Monitor)),
                    [new ObjectAttribute { Name = "LotID", Value = SecsItem.A("LOT-7") }],
                    cancellationToken: cancellationToken);

                Console.WriteLine($"   S14F11 -> {string.Join(", ", mistaken.Errors)}");
                ok &= !mistaken.IsSuccessful;

                var takenOut = await objects.DeleteAsync(ObjectName.Format(new ObjectName("Substrate", Monitor)), cancellationToken: cancellationToken);

                Console.WriteLine($"   S14F11 -> OBJACK={takenOut.Acknowledgement}, tracked={substrates.FindSubstrate(Monitor) is not null}");
                ok &= registered.Status.IsSuccessful
                    && !twice.Status.IsSuccessful
                    && monitor is { SourceLocationId: LoadLockLocation, LocationId: LoadLockLocation, Usage: SubstrateUsage.Test }
                    && takenOut.IsSuccessful
                    && substrates.FindSubstrate(Monitor) is null;

                Console.WriteLine();
                Console.WriteLine("-- and a lot of three process jobs runs itself: E94 to E40 --");
                Console.WriteLine();

                const string Lot = "CJ-LIST";
                string[] listed = ["PJ-A", "PJ-B", "PJ-C"];

                // E94 numbers its transitions, and a machine usually has a collection event for each. This
                // one's queue holds two, and says so to a host that asks for a third.
                List<int> lotNumbers = [];
                EventHandler<ControlJobStateChangedEventArgs> countingLots = (_, change) => lotNumbers.Add((int)change.Transition);

                flow.Jobs.JobStateChanged += countingLots;
                flow.Jobs.QueueSpace = 2;

                foreach (var processJobId in listed)
                {
                    ok &= (await flow.ProcessHost.CreateAsync(
                        new ProcessJobDefinition { ProcessJobId = processJobId, RecipeId = StartedProgram },
                        cancellationToken)).IsAccepted;
                }

                flow.LotJobs.Attach();
                flow.Jobs.CheckProperties = flow.LotJobs.Check;
                flow.Jobs.ProcessJobStatus = flow.LotJobs.Status;

                ok &= flow.Jobs.Create(Lot, new ControlJobProperties
                {
                    Processing = [.. listed.Select(static id => new ControlJobProcessing(id))],
                }).IsAccepted;
                Console.WriteLine($"   [machine] {Lot} is queued, and there is room for {flow.Jobs.AvailableQueueSpace} more");
                ok &= flow.Jobs.AvailableQueueSpace == 1;
                ok &= flow.Jobs.SelectNext().IsAccepted && flow.Jobs.MaterialReady(Lot).IsAccepted;

                // The machine has room for one at a time, so it asks for the next when one is done.
                foreach (var processJobId in listed[..2])
                {
                    var next = flow.LotJobs.BeginNext(Lot);

                    ok &= next.ProcessJobs.SequenceEqual([processJobId]) && flow.Processes.SetupComplete(processJobId).IsAccepted;
                    Console.WriteLine($"   [machine] {processJobId} is {flow.Processes.Find(processJobId)?.State}");

                    if (processJobId == listed[0])
                    {
                        ok &= flow.Processes.MaterialProcessed(processJobId).IsAccepted;
                    }
                }

                // One is over, one is running and one has not started, and the host reads that of the lot.
                var running = SecsItem.L();

                await objects.GetAttributesAsync(
                    "ControlJob",
                    Lot,
                    ["CurrentPRJob", "PRJobStatusList"],
                    values =>
                    {
                        Console.WriteLine($"   S14F1  -> {Describe(values)}");
                        running = SecsItem.L([.. values.Attributes[0].Value.Items.ToArray().Select(static one => SecsItem.A(one.GetString()))]);
                    },
                    cancellationToken);
                ok &= running.Equals(SecsItem.L(SecsItem.A(listed[1])));

                // The host stops the lot and wants the last one kept, for a lot to come.
                var stoppedLot = await flow.JobHost.CommandAsync(Lot, ControlJobCommand.Stop, ControlJobAction.SaveJobs, cancellationToken);

                Console.WriteLine($"   S16F27 -> Stop accepted={stoppedLot.IsAccepted}: {string.Join(", ", flow.Processes.Jobs.Select(job => $"{job.ProcessJobId} is {job.State}"))}");
                Console.WriteLine($"   [cj] {Lot} is still {flow.Jobs.Find(Lot)?.State}, and is being {flow.Jobs.Find(Lot)?.Ending}");
                ok &= stoppedLot.IsAccepted
                    && flow.Jobs.Find(Lot) is { State: ControlJobState.Executing, Ending: ControlJobCompletion.Stopped }
                    && flow.Processes.Find(listed[1])?.State == ProcessJobState.Stopping
                    && flow.Processes.Find(listed[2])?.State == ProcessJobState.Queued;

                ok &= flow.Processes.StopComplete(listed[1]).IsAccepted;
                Console.WriteLine($"   [cj] {listed[1]} has stopped, so {Lot} ended {flow.Jobs.Find(Lot)?.Completion}");
                ok &= flow.Jobs.Find(Lot)?.Completion == ControlJobCompletion.Stopped;

                ok &= flow.Jobs.Delete(Lot).IsAccepted
                    && flow.Processes.Remove(listed[0]).IsAccepted
                    && flow.Processes.Remove(listed[1]).IsAccepted
                    && (await flow.ProcessHost.DequeueAsync([listed[2]], cancellationToken)).IsAccepted;

                flow.Jobs.CheckProperties = null;
                flow.Jobs.ProcessJobStatus = null;
                flow.Jobs.QueueSpace = null;
                flow.Jobs.JobStateChanged -= countingLots;
                flow.LotJobs.Detach();

                Console.WriteLine($"   [cj] {Lot} went through E94's transitions {string.Join(", ", lotNumbers)}");
                ok &= lotNumbers.SequenceEqual([1, 3, 5, 11, 13]);

                Console.WriteLine();
                Console.WriteLine("-- and the machine says where its time went: E116 --");
                Console.WriteLine();

                // Driven by hand, and that is not a shortcut - it is the point. Nothing above
                // reports what E116 reports: E40 knows a job is processing and E90 knows a wafer
                // is in process, and neither of them knows the chamber spent four minutes of it
                // standing there waiting for the next wafer. That is the fact this standard
                // exists for, and only the machine has it.
                //
                // In a real equipment these calls live inside the handlers that moved the job;
                // here they are gathered in one place so the printout reads as one story, on the
                // sample's clock so that twenty minutes of etching takes no real time at all.
                ok &= flow.Performance.BeginTask(ChamberModule, StartedProgram, PerformanceTaskType.Process)
                    .IsAccepted;

                flow.Clock.Advance(TimeSpan.FromMinutes(12));

                ok &= flow.Performance
                    .Block(ChamberModule, PerformanceBlockedReason.Unknown, "no material: the next wafer is late")
                    .IsAccepted;

                // The task is still the chamber's, which is the rule the whole package turns on:
                // these four minutes are charged to this recipe as well as to this module.
                ok &= flow.Performance.FindModule(ChamberModule)?.HasTask == true;

                flow.Clock.Advance(TimeSpan.FromMinutes(4));

                ok &= flow.Performance.Unblock(ChamberModule).IsAccepted;

                flow.Clock.Advance(TimeSpan.FromMinutes(8));

                ok &= flow.Performance.EndTask(ChamberModule).IsAccepted;

                // And then half an hour with nothing to run, which is the factory's problem
                // rather than the machine's - the distinction E116 is for.
                flow.Clock.Advance(TimeSpan.FromMinutes(36));

                if (flow.Performance.Statistics(ChamberModule) is { } spent)
                {
                    Console.WriteLine();
                    Console.WriteLine(
                        $"   {ChamberModule}: {spent.TimeBusy} working, {spent.TimeBlocked} stuck, "
                        + $"{spent.TimeIdle} waiting for work - {spent.BusyShare:P0} utilised");

                    // Twenty working, four stuck, thirty-six idle: the three add up to the window,
                    // which is the invariant the package is built to keep.
                    ok &= spent.Total == spent.TimeIdle + spent.TimeBusy + spent.TimeBlocked
                        && spent.TasksCompleted == 1;
                }
                else
                {
                    ok = false;
                }

                Console.WriteLine();

                await objects.GetAttributesAsync(
                    PerformanceObjectProvider.TrackerType,
                    ChamberModule,
                    ["EPTState", "PreviousEPTState", "EPTStateTime", "PreviousTaskName", "Transition"],
                    values => Console.WriteLine($"   S14F1  -> {Describe(values)}"),
                    cancellationToken);

                // What the factory calls the chamber is the factory's to say, and it is the one
                // thing here that is.
                var named = await objects.SetAttributesAsync(
                    PerformanceObjectProvider.TrackerType,
                    ChamberModule,
                    [new ObjectAttribute { Name = "EPTElementName", Value = SecsItem.A("ETCH-A") }],
                    cancellationToken);

                Console.WriteLine($"   S14F3  -> {ChamberModule} is called {flow.Performance.FindModule(ChamberModule)?.ElementName} now");
                ok &= named.Errors.Count == 0 && flow.Performance.FindModule(ChamberModule)?.ElementName == "ETCH-A";

                // And the refusal that makes the figures worth reading: a host that could write
                // "busy" here could record this chamber as productive while it stood empty.
                var told = await objects.SetAttributesAsync(
                    PerformanceObjectProvider.TrackerType,
                    ChamberModule,
                    [new ObjectAttribute { Name = "EPTState", Value = SecsItem.U1((byte)PerformanceState.Busy) }],
                    cancellationToken);

                Console.WriteLine($"   S14F3  -> {told.Errors[0]}: a module's state is observed, not assigned");
                ok &= told.Errors is [{ Code: ServiceErrorCodes.ReadOnlyAttribute }];

                Console.WriteLine();
                Console.WriteLine("-- and the shift adds up: E10, and E79's OEE on top of it --");
                Console.WriteLine();

                // A clean shift from here, on the same clock E116 has been using: the two
                // standards are the same day seen from different distances.
                var tool = _productivity!;

                ok &= tool.Reset().IsAccepted;

                // Four hours nobody staffed, two hours of planned maintenance, four hours with
                // nothing to run, ten hours producing, two hours broken, two hours qualifying the
                // new pump. A hundred wafers out, ninety good, five minutes each at the tool's
                // theoretical rate.
                (EquipmentState State, string Reason, int Hours)[] shift =
                [
                    (EquipmentState.NonScheduled, "night shift unstaffed", 4),
                    (EquipmentState.ScheduledDowntime, "preventive maintenance", 2),
                    (EquipmentState.Standby, "no material", 4),
                    (EquipmentState.Productive, string.Empty, 10),
                    (EquipmentState.UnscheduledDowntime, "pump failed", 2),
                    (EquipmentState.Engineering, "qualifying the new pump", 2),
                ];

                foreach (var (state, reason, hours) in shift)
                {
                    ok &= tool.MoveTo(state, reason).IsAccepted;
                    flow.Clock.Advance(TimeSpan.FromHours(hours));

                    if (state is EquipmentState.Productive)
                    {
                        tool.RecordUnits(100, 90, TimeSpan.FromMinutes(5));
                        tool.RecordCycles(100);
                    }
                }

                var shiftReport = tool.Report();

                Console.WriteLine(
                    $"   {shiftReport.Productive} producing, {shiftReport.Standby} on standby, "
                    + $"{shiftReport.Downtime} down, {shiftReport.NonScheduled} not scheduled");

                // The two denominators, which is the distinction E10 exists to force. Both are
                // right; they answer different questions.
                Console.WriteLine(
                    $"   available  {shiftReport.Availability:P0} of the time we asked for the tool, "
                    + $"{shiftReport.AvailabilityEfficiency:P0} of the whole day");
                Console.WriteLine(
                    $"   utilised   {shiftReport.OperationalUtilisation:P0} / {shiftReport.TotalUtilisation:P0}");
                Console.WriteLine(
                    $"   MTBF {shiftReport.MeanTimeBetweenFailures}, MTTR {shiftReport.MeanTimeToRepair}, "
                    + $"MCBF {shiftReport.MeanCyclesBetweenFailures:F0} over {shiftReport.Failures} failure(s)");
                Console.WriteLine(
                    $"   OEE {shiftReport.OverallEquipmentEfficiency:P1} = "
                    + $"{shiftReport.AvailabilityEfficiency:P1} x {shiftReport.OperationalEfficiency:P1} x "
                    + $"{shiftReport.RateEfficiency:P1} x {shiftReport.QualityEfficiency:P1}");

                // The six buckets add up to the window, and the four factors multiply out to the
                // whole - the two invariants the package is built to keep, checked here against a
                // day the sample actually lived rather than one a test made up.
                ok &= shiftReport.Total == TimeSpan.FromHours(24)
                    && shiftReport.NonScheduled + shiftReport.UnscheduledDowntime
                        + shiftReport.ScheduledDowntime + shiftReport.Engineering
                        + shiftReport.Standby + shiftReport.Productive == shiftReport.Total
                    && Math.Abs(
                        (shiftReport.AvailabilityEfficiency * shiftReport.OperationalEfficiency
                            * shiftReport.RateEfficiency * shiftReport.QualityEfficiency)
                        - shiftReport.OverallEquipmentEfficiency) < 1e-9;

                // And where the number actually goes. E10 has no message, so availability is a GEM
                // status variable like any other - read with S1F3, by a host that has never heard
                // of E10.
                using (var read = await host.ReadStatusAsync([AvailabilityVariable], cancellationToken))
                {
                    var published = read.Item is { IsList: true, Count: > 0 } body
                        ? body.Items[0].FirstValueOrDefault<double>()
                        : -1d;

                    Console.WriteLine($"   S1F3   -> the host reads Availability = {published:F4}");
                    ok &= Math.Abs(published - shiftReport.AvailabilityEfficiency) < 1e-6;
                }

                Console.WriteLine();
                Console.WriteLine("-- and then nobody types it in: E116 drives E10 --");
                Console.WriteLine();

                // Everything above moved the E10 tracker by hand. This moves nothing but E116, on
                // the module that is the tool, and the shift follows - which is the whole of what
                // the join is for.
                flow.Flow.MappingMissing += (_, args) => Console.WriteLine(
                    $"   [flow] nothing maps {args.PerformanceState}"
                    + (args.TaskType is PerformanceTaskType.NoTask ? string.Empty : $" '{args.TaskType}'")
                    + (args.BlockedReason is PerformanceBlockedReason.NotBlocked ? string.Empty : $" '{args.BlockedReason}'")
                    + $", so it is charged to {args.Charged}");

                ok &= tool.Reset().IsAccepted;
                ok &= flow.Flow.Apply().IsAccepted;

                Console.WriteLine($"   the tool is {tool.State} because {MachineModule} is idle and the shift is staffed");

                (string What, Action Do, int Hours)[] followed =
                [
                    ("the machine starts a lot",
                        () => flow.Performance.BeginTask(MachineModule, StartedProgram, PerformanceTaskType.Process),
                        9),
                    ("the next carrier is late",
                        () => flow.Performance.Block(
                            MachineModule,
                            PerformanceBlockedReason.Unknown,
                            "no material: the load port is empty"),
                        3),
                    ("and then somebody opens the door",
                        () => flow.Performance.Block(
                            MachineModule,
                            PerformanceBlockedReason.SafetyThreshold,
                            "maintenance hatch"),
                        1),
                    ("the door is shut again",
                        () => flow.Performance.Unblock(MachineModule),
                        10),
                    ("and the lot is finished",
                        () => flow.Performance.EndTask(MachineModule),
                        1),
                ];

                foreach (var (what, act, hours) in followed)
                {
                    act();

                    Console.WriteLine($"   {what,-34} -> E10 is now {tool.State}");
                    flow.Clock.Advance(TimeSpan.FromHours(hours));
                }

                var followedReport = tool.Report();

                Console.WriteLine();
                Console.WriteLine(
                    $"   {followedReport.Productive} producing, {followedReport.Standby} on standby, "
                    + $"{followedReport.UnscheduledDowntime} broken - and nobody touched the E10 tracker");
                Console.WriteLine(
                    $"   available {followedReport.Availability:P1}, "
                    + $"{followedReport.Failures} failure(s), MTTR {followedReport.MeanTimeToRepair}");

                // The interlock is the point. The module was blocked before it and blocked after it,
                // and E10 had to move, because a door somebody opened is the tool's fault and
                // a late carrier is not.
                ok &= followedReport.Total == TimeSpan.FromHours(24)
                    && followedReport.Productive == TimeSpan.FromHours(19)
                    && followedReport.Standby == TimeSpan.FromHours(4)
                    && followedReport.UnscheduledDowntime == TimeSpan.FromHours(1)
                    && followedReport.Failures == 1
                    && followedReport.Repairs == 1;
            }

            Console.WriteLine();
            Console.WriteLine("-- and a second lot, asked for before its boxes arrive: E87 drives E94 --");
            Console.WriteLine();

            {
                // The other order, and the one a fab usually runs in: the host asks for a lot and
                // the material handler brings the boxes afterwards. Nothing in this section calls
                // the control job manager at all after Select - the join does it.
                const string NextJob = "CJ-2";
                const string LeftBox = "CAR-002";
                const string RightBox = "CAR-003";

                machine.AddPort(2);
                machine.SetServiceStatus(2, inService: true);
                machine.SetTransferState(2, PortTransferState.ReadyToLoad);
                machine.AddPort(3);
                machine.SetServiceStatus(3, inService: true);
                machine.SetTransferState(3, PortTransferState.ReadyToLoad);

                // One box is bound to its port and the other only announced. Either way the machine knows
                // the name when it reads it and has nothing to ask.
                var expected = new CarrierProperties { SlotMap = SlotMap };

                ok &= (await flow.Host.BindAsync(LeftBox, 2, expected, cancellationToken)).IsAccepted;
                ok &= (await flow.Host.NotifyAsync(RightBox, expected, cancellationToken)).IsAccepted;

                Console.WriteLine($"   S3F17  -> {LeftBox} is bound to port 2, which is {machine.FindPort(2)?.ReservationState}");

                ok &= flow.Jobs.Create(NextJob, [LeftBox, RightBox]).IsAccepted;
                ok &= flow.Jobs.Select(NextJob).IsAccepted;

                // Nothing has arrived, so the answer names both boxes rather than starting.
                var waiting = flow.CarrierJobs.Check(NextJob);

                Console.WriteLine($"   [cj] {NextJob} selected, and {waiting.Refused.Count} of 2 carrier(s) are not here yet");
                ok &= !waiting.IsAccepted && waiting.Refused.Count == 2;

                // One box up. Still one short, and the join says nothing: a quorum is the point.
                machine.PlaceCarrier(2);
                machine.ReadCarrierId(2, LeftBox);
                machine.ReadSlotMap(LeftBox, SlotMap);

                Console.WriteLine($"   [cj] {LeftBox} in, and {NextJob} is {flow.Jobs.Find(NextJob)?.State} - one box short");
                ok &= flow.Jobs.Find(NextJob)?.State == ControlJobState.Selected;

                // And the second. This is the line the whole package is for.
                machine.PlaceCarrier(3);
                machine.ReadCarrierId(3, RightBox);
                machine.ReadSlotMap(RightBox, SlotMap);

                Console.WriteLine($"   [cj] {RightBox} in, and {NextJob} is {flow.Jobs.Find(NextJob)?.State} - nobody called E94");
                ok &= flow.Jobs.Find(NextJob)?.State == ControlJobState.Executing;

                // The other direction is a method, and the README says why: both managers raise
                // inside their own lock, so only one of the two may listen.
                ok &= flow.CarrierJobs.ClaimCarriers(NextJob).Count == 2;

                // The lot after it is selected already, and its material is there. It waits for room.
                const string LotAfter = "CJ-AFTER";

                ok &= flow.Jobs.Create(LotAfter).IsAccepted
                    && flow.Jobs.SelectNext().IsAccepted
                    && flow.Jobs.MaterialReady(LotAfter).IsAccepted;
                Console.WriteLine($"   [cj] {string.Join(", ", flow.Jobs.CurrentJobs.Select(static job => $"{job.ControlJobId} is {job.State}"))}");
                ok &= flow.Jobs.Find(LotAfter) is { State: ControlJobState.Selected, IsMaterialReady: true };

                // One box finishes and one is stopped - a jammed robot, a wafer somebody pulled.
                machine.EndAccess(LeftBox);
                machine.EndAccess(RightBox, stopped: true);

                // So the lot does not complete itself, and the bridge has already printed why:
                // MaterialFinished records Completed, and a stopped box says the opposite.
                Console.WriteLine($"   [cj] {NextJob} is still {flow.Jobs.Find(NextJob)?.State}, waiting for the host");
                ok &= flow.Jobs.Find(NextJob)?.State == ControlJobState.Executing;

                // Which the host does, with the ending that tells the truth. On the machine side
                // here rather than over an S16F27 - that path is two hundred lines up, and what
                // this section is about is which of these calls nobody had to make.
                ok &= flow.Jobs.Command(NextJob, ControlJobCommand.Abort).IsAccepted;

                Console.WriteLine($"   [cj] the host aborts it, and {NextJob} ended {flow.Jobs.Find(NextJob)?.Completion}");
                ok &= flow.Jobs.Find(NextJob)?.Completion == ControlJobCompletion.Aborted;

                Console.WriteLine($"   [cj] and that is when {LotAfter} is {flow.Jobs.Find(LotAfter)?.State}");
                ok &= flow.Jobs.Find(LotAfter)?.State == ControlJobState.Executing
                    && flow.Jobs.MaterialFinished(LotAfter).IsAccepted
                    && flow.Jobs.Delete(LotAfter).IsAccepted;

                // And now the other direction, which here has nothing to do - the point worth
                // keeping. The machine let both boxes go itself, and that is what ended the job,
                // so the job's ending has nothing left to carry back. E87 says so for each of
                // them rather than pretending: an access that is already over cannot be ended.
                var released = flow.CarrierJobs.ReleaseCarriers(NextJob);

                Console.WriteLine(
                    $"   [cj] {released.Count} carrier(s) to release, {released.Refused.Count} already done with "
                    + $"- {LeftBox} is {machine.FindCarrier(LeftBox)?.AccessStatus}, "
                    + $"{RightBox} is {machine.FindCarrier(RightBox)?.AccessStatus}");

                // ReleaseCarriers earns its keep the other way round: a host that aborts a lot
                // while the machine still holds the boxes. Then these two would be InAccess and
                // both would come back stopped. Which direction ran first is the whole difference,
                // and neither standard can tell on its own.
                ok &= released.Count == 0
                    && released.Refused.Count == 2
                    && machine.FindCarrier(LeftBox)?.AccessStatus == CarrierAccessStatus.CarrierComplete
                    && machine.FindCarrier(RightBox)?.AccessStatus == CarrierAccessStatus.CarrierStopped;

                // The boxes are taken away, and with the second of them there is no such lot any more.
                foreach (var portId in (byte[])[2, 3])
                {
                    ok &= flow.Jobs.Find(NextJob) is not null
                        && machine.SetTransferState(portId, PortTransferState.ReadyToUnload).IsAccepted
                        && machine.RemoveCarrier(portId).IsAccepted;
                    Console.WriteLine($"   [cj] port {portId} is empty, and {NextJob} is {(flow.Jobs.Find(NextJob) is null ? "gone" : "still here")}");
                }

                ok &= flow.Jobs.Find(NextJob) is null;
            }

            Console.WriteLine();
            Console.WriteLine("-- and the machine is switched off and on again --");
            Console.WriteLine();

            {
                // Every state machine in this sample can be written down and read back. Nothing
                // here touches a wire: a snapshot is a plain object, and where it goes - a file, a
                // row, a key - is the application's, which is why none of these packages depends
                // on a serializer.
                var carriers = machine.Capture();
                var wafers = flow.Substrates.Capture();
                var controlJobs = flow.Jobs.Capture();
                var performance = flow.Performance.Capture();
                var shift = _productivity!.Capture();

                Console.WriteLine(
                    $"   [state] {carriers.Carriers.Count} carrier(s), {wafers.Substrates.Count} substrate(s), "
                    + $"{controlJobs.Jobs.Count} control job(s), {performance.Modules.Count} module(s) written down");

                // Three hours off, and then a brand new set of everything - as after an upgrade.
                flow.Clock.Advance(TimeSpan.FromHours(3));

                var restartedCarriers = new CarrierManager();

                restartedCarriers.AddPort(1);
                restartedCarriers.SetServiceStatus(1, inService: true);

                var restartedCarrierReport = restartedCarriers.Restore(carriers);
                var restartedSubstrates = new SubstrateTracker();
                var restartedSubstrateReport = restartedSubstrates.Restore(wafers);
                var restartedJobs = new ControlJobManager();
                var restartedJobReport = restartedJobs.Restore(controlJobs);

                Console.WriteLine();

                foreach (var (what, why) in restartedCarrierReport.Adjusted
                    .Concat(restartedSubstrateReport.Adjusted)
                    .Concat(restartedJobReport.Adjusted))
                {
                    Console.WriteLine($"   [state] {what}: {why}");
                }

                // What a host is entitled to be told: the lot is still known and nothing about it
                // is believed.
                var box = restartedCarriers.FindCarrier(CarrierName);

                Console.WriteLine();
                Console.WriteLine(
                    $"   {CarrierName} is still known - {box?.IdStatus}, {box?.AccessStatus}, "
                    + $"verified: {box?.IsVerified} - so the sequence that confirms it runs again");

                ok &= box is not null
                    && box.IdStatus == CarrierIdStatus.IdNotRead
                    && box.SlotMapStatus == CarrierSlotMapStatus.SlotMapNotRead
                    && box.AccessStatus == CarrierAccessStatus.CarrierStopped
                    && !box.IsVerified;

                // And a host asking the restarted machine gets the same answer, because E87's
                // attributes are read off the same carrier objects.
                ok &= restartedCarriers.Carriers.Count == carriers.Carriers.Count;

                // E116 and E10 are the pair worth watching, because they answer the same question
                // about those three hours differently - and both answers are in the two reports.
                var restartedPerformance = new PerformanceTracker(flow.Clock);

                restartedPerformance.AddModule(MachineModule);
                restartedPerformance.AddModule(ChamberModule);

                var performanceReport = restartedPerformance.Restore(performance);
                var restartedShift = new ProductivityTracker(flow.Clock);
                var shiftReport = restartedShift.Restore(shift);

                Console.WriteLine();
                Console.WriteLine(
                    $"   E116: {performanceReport.Unaccounted} unaccounted for, charged to nothing "
                    + "- none of its three states means switched off");
                Console.WriteLine(
                    $"   E10 : {shiftReport.Unaccounted} charged to {shiftReport.UnaccountedChargedTo} "
                    + "- every E10 ratio divides by its buckets, so they have to add up");

                var restored = restartedShift.Report();

                Console.WriteLine(
                    $"   and they do: {restored.Total} = "
                    + $"{restored.NonScheduled + restored.UnscheduledDowntime + restored.ScheduledDowntime + restored.Engineering + restored.Standby + restored.Productive}");

                ok &= performanceReport.Unaccounted == TimeSpan.FromHours(3)
                    && shiftReport.Unaccounted == TimeSpan.FromHours(3)
                    && shiftReport.UnaccountedChargedTo == EquipmentState.UnscheduledDowntime
                    && restored.Total == restored.NonScheduled + restored.UnscheduledDowntime
                        + restored.ScheduledDowntime + restored.Engineering + restored.Standby
                        + restored.Productive;

                // And the wafers, which are the one thing a snapshot keeps that the machine
                // observed: nothing here can look inside a chamber.
                Console.WriteLine(
                    $"   and {restartedSubstrates.Substrates.Count} wafer(s) are still where they were, "
                    + "because nothing here can look inside a chamber to find out again");

                ok &= restartedSubstrates.Substrates.Count == wafers.Substrates.Count;
            }

            Console.WriteLine();
            Console.WriteLine("-- and then the carrier leaves --");
            Console.WriteLine();

            // The lot is done. The machine says that it may be taken, the host has it let go, and once
            // it is off the port there is no such carrier here.
            machine.EndAccess(CarrierName);
            machine.SetTransferState(1, PortTransferState.ReadyToUnload);

            var release = await flow.Host.PerformAsync(
                new CarrierActionRequest { Action = CarrierActions.CarrierRelease, CarrierId = CarrierName, PortId = 1 },
                cancellationToken);

            machine.RemoveCarrier(1);

            Console.WriteLine(
                $"   S3F17  -> CarrierRelease CAACK={release.Acknowledgement}, and port 1 is "
                + $"{machine.FindPort(1)?.AssociationState} and {machine.FindPort(1)?.TransferState}");
            ok &= release.IsAccepted && machine.FindCarrier(CarrierName) is null;
        }

        Console.WriteLine();
        Console.WriteLine("-- and asks for a stream that is not there --");
        Console.WriteLine();

        // The one message here that goes to the connection rather than through GemHost, because
        // GemHost covers what the equipment side of this library implements and stream 20 is not
        // part of that. A host that needs a message outside the set still has the link: the helper
        // is a layer over it, not a wall in front of it.
        //
        // Stream 20, which is SEMI E170's and which no package here serves. Every stream this probe
        // used before it was served in the end. Posted with W=0, because an S9 is what comes back
        // instead of a secondary.
        using (var absent = new SecsMessage(20, 1, replyExpected: false) { Item = SecsItem.U4(1u) })
        {
            await link.PostAsync(absent, cancellationToken);
        }

        await WaitUntilAsync(() => !ErrorReports.IsEmpty, "an error report to come back");

        while (ErrorReports.TryDequeue(out var report))
        {
            Console.WriteLine($"   {report}");
        }

        // Which streams more than one source prints, which is the question to ask before writing a
        // codec from the catalogue.
        foreach (var number in new byte[] { 6, 16, 19 })
        {
            if (SecsCatalog.TryGetStream(number, out var stream))
            {
                Console.WriteLine(
                    $"   {stream}: {stream!.ConfirmedCount} of {stream.Messages.Count} message(s) confirmed by a second source");
            }
        }

        // And the check. Item names never travel, so a layer left out is read into the wrong
        // variable at the far end - and two ends of one library agree about it either way.
        using var flat = new SecsMessage(6, 11, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U4(1), SecsItem.U4(100), SecsItem.L(SecsItem.U4(7))),
        };

        var misbuilt = flat.Catalogued()!.FindMismatch(flat);
        Console.WriteLine($"   {flat.Describe()}: {misbuilt}");
        ok &= misbuilt is not null;

        return ok;
    }

    /// <summary>Wires the three things a machine may say unprompted into the queues above.</summary>
    /// <param name="host">The host.</param>
    /// <remarks>
    /// Three event handlers in place of three routing-table entries that each had to parse a body
    /// and build an acknowledgement. The acknowledgement is still this host's decision - every one
    /// of these event arguments carries a settable code - but the default is the right one and the
    /// parsing is done.
    /// </remarks>
    private static void Subscribe(GemHost host)
    {
        host.EventReportReceived += (_, e) =>
        {
            var values = 0;

            foreach (var report in e.Reports)
            {
                values += report.Values.Count;
            }

            // e.Function, not a hard-coded 11: an S6F13 arrives here too.
            Reports.Enqueue(
                $"S6F{e.Function} arrived: CEID={e.EventId}, {e.Reports.Count} report(s), {values} value(s)");
        };

        // S6F3 and S6F9, whose groups name themselves.
        host.DiscreteDataReceived += (_, e) => Reports.Enqueue(
            $"S6F{e.Function} arrived: {e.Data}"
            + string.Concat(e.Data.DataSets.Select(static set => $", {set.Id} [{string.Join(", ", set.Values)}]")));

        host.AlarmReceived += (_, e) => Reports.Enqueue($"S5F1 arrived: {e.Alarm}");

        // Its own event, not AlarmReceived, although both are stream 5. A post says what can be
        // done about it, and a completed recovery says how it went.
        host.ExceptionReceived += (_, e) => Reports.Enqueue(
            $"S5F{(byte)e.Stage} arrived ({e.Stage}): {e.Exception}"
            + (e.Exception.Recoveries.Count > 0 ? $" [{string.Join(", ", e.Exception.Recoveries)}]" : string.Empty)
            + (e.Recovery is { } recovery ? $" - {recovery}" : string.Empty));

        // S10F7 has no reply at all, so these arguments carry no code to set - the same position
        // stream 9 is in. A host acts on it or it does not.
        host.MultiBlockNotAllowed += (_, e) => Reports.Enqueue($"S10F7 arrived: {e}");

        // S6F5 grants by default, so this handler is here to show where a host would refuse -
        // a handshake whose only purpose is to let a host say no should not say no by silence.
        host.MultiBlockInquired += (_, e) =>
            Reports.Enqueue($"S6F5 asked for {e.Length}; answering {e.Grant}");

        host.TerminalRequestReceived += (_, e) => Reports.Enqueue($"S10F1 arrived: {e}");

        host.ErrorReported += (_, e) =>
        {
            // Barbatos.SecsGem.Catalog earning its place. Without it this line reads
            // "S9F3 came back: S7F1 is not implemented", which is correct and makes you go and
            // look both of them up.
            var offending = "an unknown message";
            var firmness = string.Empty;

            if (e.OffendingHeader.Length == MessageHeader.Length)
            {
                var header = MessageHeader.Parse(e.OffendingHeader.Span);
                offending = SecsCatalog.Describe(header.Stream, header.Function);

                // And whether the sources agree on that row, which is the honest footnote to naming
                // a message nobody here has seen implemented.
                if (SecsCatalog.TryGetMessage(header.Stream, header.Function, out var row) && !row!.IsConfirmed)
                {
                    firmness = " - and the public sources do not agree on its body";
                }
            }
            else if (e.Description.Length > 0)
            {
                offending = e.Description;
            }

            ErrorReports.Enqueue(
                $"{SecsCatalog.Describe(9, e.Function)} came back: {offending} is not implemented{firmness}");
        };
    }

    /// <summary>Prints one object's attributes, whatever shape their values turn out to be.</summary>
    /// <param name="values">What came back.</param>
    /// <returns>A line for the console.</returns>
    /// <remarks>
    /// Called inside the callback that reads a get, which is the only place the values are alive:
    /// an attribute value is a view into the reply, and the reply is gone when the method returns.
    /// This builds a string there and then rather than keeping the items.
    /// </remarks>
    private static string Describe(ObjectAttributeValues values)
    {
        List<string> parts = [];

        foreach (var attribute in values.Attributes)
        {
            var value = attribute.Value;

            parts.Add($"{attribute.Name} = " + (value.Format switch
            {
                SecsFormat.F8 => value.FirstValueOrDefault<double>().ToString("0.##", CultureInfo.InvariantCulture),
                SecsFormat.F4 => value.FirstValueOrDefault<float>().ToString("0.##", CultureInfo.InvariantCulture),
                // "(none)" rather than nothing at all, because a zero-length item is how this
                // stack says a value is absent - E94's Completion while a job is still running,
                // for one - and a blank after an equals sign reads like a bug.
                SecsFormat.ASCII => value.Count == 0 ? "(none)" : value.GetString(),
                SecsFormat.Boolean => value.FirstValueOrDefault<bool>() ? "true" : "false",
                SecsFormat.U1 or SecsFormat.Binary => value.Count == 0
                    ? "(none)"
                    : value.FirstValueOrDefault<byte>().ToString(CultureInfo.InvariantCulture),
                SecsFormat.U2 => value.FirstValueOrDefault<ushort>().ToString(CultureInfo.InvariantCulture),
                SecsFormat.U4 => value.FirstValueOrDefault<uint>().ToString(CultureInfo.InvariantCulture),
                _ when value.IsList => $"a list of {value.Count}",
                _ => $"{value.Format}[{value.Count}]",
            }));
        }

        return $"{values.ObjectId}: {(parts.Count == 0 ? "no attributes" : string.Join(", ", parts))}";
    }

    private static async Task WaitUntilAsync(Func<bool> condition, string what)
    {
        for (var attempt = 0; attempt < 10_000; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(2).ConfigureAwait(false);
        }

        throw new TimeoutException($"Timed out waiting for {what}.");
    }

    /// <summary>What this machine's recipes are made of: two commands and their parameters.</summary>
    private static GemProcessCapabilities RecipeCapabilities() => new(
        "BRBTOS-1",
        "0.1.0",
        [
            new GemProcessCommandSpecification(
                12,
                "SETPOINT",
                [
                    new("ZONE", GemProcessParameterKind.Text) { IsRequired = true, Templates = ["ZONE-"] },
                    new("LEVEL", GemProcessParameterKind.Numeric) { IsRequired = true, LowerLimit = 0, UpperLimit = 400, Units = "degC" },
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
    };

    private static async Task Quietly(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Every loop is being torn down on purpose.
        }
    }
}
