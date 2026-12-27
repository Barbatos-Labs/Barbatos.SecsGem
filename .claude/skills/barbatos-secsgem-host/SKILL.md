---
name: barbatos-secsgem-host
description: Write the host side of a GEM interface with Barbatos.SecsGem.Gem - establish communications, define and link reports, receive collection events and alarms, read status variables and constants, send remote commands and recipes, fetch spooled data. Use this whenever a .NET program is the fab host, MES, station controller or data collector that talks to semiconductor equipment over SECS/GEM, or when AddGemHost or GemHost appears in the code.
---

# The host's side of GEM

`GemHost` has a method for each request GEM lets a host make, and an event for what the machine says by
itself. Read `barbatos-secsgem-setup` first for the link.

## A host that collects data

```csharp
// Program.cs
using Barbatos.SecsGem;
using Barbatos.SecsGem.Gem;
using Barbatos.SecsGem.Hsms;

var builder = Host.CreateApplicationBuilder(args);

builder.Services
    .AddSecsGem(builder.Configuration)          // Mode: Active, IpAddress: the machine's
    .UseTcp()
    .AddGemHost(builder.Configuration)
    .RunAsHostedService();
builder.Services.AddHostedService<Collector>();

await builder.Build().RunAsync();

public sealed class Collector(GemHost host, HsmsConnection connection, ILogger<Collector> logger) : BackgroundService
{
    private const uint ProcessEnd = 1_001;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Listen before asking: the first report can come at once.
        host.EventReportReceived += OnEvent;
        host.AlarmReceived += (_, e) => logger.LogWarning("Alarm {Id}: {Text}", e.Alarm.Id, e.Alarm.Text);

        while (!stoppingToken.IsCancellationRequested)
        {
            while (!connection.IsSelected)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
            }

            try
            {
                await ConfigureAsync(stoppingToken);
            }
            catch (SecsException failure)
            {
                logger.LogError(failure, "The machine could not be configured");
                await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
                continue;
            }

            while (connection.IsSelected)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
            }
        }
    }

    private async Task ConfigureAsync(CancellationToken cancellationToken)
    {
        Require(await host.EstablishCommunicationsAsync(cancellationToken), GemCommunicationAcknowledgement.Accepted);

        // In this order. Each step is refused while something of the last run is in its way.
        Require(await host.EnableEventsAsync(enable: false, [], cancellationToken), GemEnableEventAcknowledgement.Accepted);
        Require(await host.DeleteAllReportsAsync(cancellationToken), GemDefineReportAcknowledgement.Accepted);
        Require(await host.DefineReportsAsync([(6_000, [10, 2])], cancellationToken), GemDefineReportAcknowledgement.Accepted);
        Require(await host.LinkEventsAsync([(ProcessEnd, [6_000])], cancellationToken), GemLinkReportAcknowledgement.Accepted);
        Require(await host.EnableEventsAsync(enable: true, [ProcessEnd], cancellationToken), GemEnableEventAcknowledgement.Accepted);

        // A machine that spooled while this host was away reports nothing new until it is asked.
        // NothingSpooled is an ordinary answer, and a machine without a spool refuses the message.
        try
        {
            var spooled = await host.RequestSpooledDataAsync(GemSpooledDataRequest.Transmit, cancellationToken);
            logger.LogInformation("Spooled data: {Answer}", spooled);
        }
        catch (SecsRefusedException)
        {
            logger.LogInformation("This machine does not spool");
        }
    }

    private void OnEvent(object? sender, GemEventReportEventArgs e)
    {
        if (e.EventId != ProcessEnd || e.Reports is not [{ Values: [var lot, var pressure] }])
        {
            return;
        }

        // Copy the values out here: the items are released when this returns.
        logger.LogInformation("Lot {Lot} ended at {Pressure} mbar", lot.GetString(), pressure.FirstValue<double>());
    }

    private static void Require<T>(T answer, T expected)
        where T : struct, Enum
    {
        if (!EqualityComparer<T>.Default.Equals(answer, expected))
        {
            throw new SecsException($"The machine answered {typeof(T).Name}.{answer}.");
        }
    }
}
```

- **Look at every acknowledgement.** A refusal is a return value, not an exception, and a report that was
  not defined shows itself only as an event that never comes. The enums have the codes' names.
- The values of a report come in the order in which the host defined the report.
- `EnableEventsAsync(enable: false, [])` with an empty list means every event. So does an empty list in
  most GEM requests: pass one only when you mean all.
- Handlers of the events run one at a time and hold up the next message. Copy, put on a
  `Channel<T>`, return. Set `e.Acknowledgement` when the data could not be kept.

## Asking and commanding

```csharp
using var status = await host.ReadStatusAsync([2, 3], cancellationToken);
var pressure = status.Item![0].FirstValue<double>();        // values in the order asked for

var result = await host.SendHostCommandAsync("START", [("LOTID", "LOT-1")], cancellationToken);

if (!result.IsAccepted)
{
    foreach (var fault in result.Faults)
    {
        logger.LogWarning("{Parameter}: {Reason}", fault.Name, fault.Acknowledgement);
    }
}

var answer = await host.WriteConstantsAsync([(100, SecsItem.F8(2.5))], cancellationToken);
```

`IsAccepted` covers both `Accepted` and `CompletionLater`; with the second the end of the work comes as an
event. Ask a machine what it has with `ReadStatusNamelistAsync`, `ReadConstantNamelistAsync`,
`ReadCollectionEventNamelistAsync` and `ListAlarmsAsync` rather than hard-coding what the interface
document says.

The item types have to be the ones the machine wants. `SecsItem.F8(2.5)` for a constant that is a `U4` is
refused, or worse; the constant's description or the interface document says which.

## What can be thrown

| Exception | Meaning | Usual answer |
|---|---|---|
| `SecsTimeoutException` | no reply within T3 | log it; the link itself may be fine |
| `SecsRefusedException` with `Refusal` `Aborted` | function 0: the machine is off-line | wait, or `RequestOnlineAsync()` |
| `SecsRefusedException`, another `Refusal` | the machine does not know the message | do not send it again |
| `SecsDecodeException`, `SecsException` | an answer that could not be read, or no link | log it with the message as SML |

All of them derive from `SecsException`.

## Recipes

`SendProcessProgramAsync`, `RequestProcessProgramAsync`, `DeleteProcessProgramsAsync` and
`ListProcessProgramsAsync` move them. `RequestProcessProgramAsync` answers `null` only when the machine has
none of that name. A recipe that is too large for one message goes over `Barbatos.SecsGem.DataSets`.
