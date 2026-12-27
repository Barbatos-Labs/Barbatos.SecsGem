---
name: barbatos-secsgem-troubleshooting
description: Diagnose a SECS/GEM link built with Barbatos.SecsGem from its symptom - no connection, connected but not selected, T3 timeouts, S9F1/F3/F5/F7, SxF0, reports or alarms that never arrive, a refused report definition, a remote command that is refused, ObjectDisposedException, wrong values. Use this whenever a Barbatos.SecsGem host or machine does not connect, does not answer, drops the link, or sends and reads the wrong thing, before changing timers or code, because these symptoms have few causes and longer timeouts hide them.
---

# Finding what is wrong with a link

Get three facts first: `connection.State`, on a machine `equipment.CommunicationState` and
`equipment.ControlState`, and the last messages as SML. Turn the library's log up:

```json
{ "Logging": { "LogLevel": { "Barbatos.SecsGem": "Debug" } } }
```

Then work upwards: TCP, selected, communicating, on-line, reports defined, event enabled. A symptom higher
up usually has its cause at the first step that is missing.

## It does not connect

| What you see | Look at |
|---|---|
| A host on another computer is refused | the machine's `IpAddress`. The default `127.0.0.1` accepts only its own computer; use `0.0.0.0` or the address of the card |
| Neither end does anything | `RunAsHostedService()` is missing, or the application never started its host |
| Both wait | both are `Passive`. One end has to be `Active` |
| Both try to connect | both are `Active` |
| Connects, then drops after some seconds | nobody selected within T7: the other end is no HSMS-SS peer, or a second host has the machine. HSMS-SS allows one |
| Reconnects only after a while | T5 is the wait between attempts, and is meant to be there |
| `OptionsValidationException` at the start | the message names the setting. Correct the setting |

## Selected, and nothing is answered

| What you see | Meaning |
|---|---|
| S9F1 | the two `DeviceId`s differ |
| S9F3, S9F5; `SecsRefusedException` `UnrecognizedStream` or `UnrecognizedFunction` | the far end has no handler. On a machine of yours a call such as `AddGemSpooling()` is missing |
| S9F7; `IllegalData` | the body could not be decoded. Compare it with the catalogue: `barbatos-secsgem-messages` |
| SxF0; `Aborted` | the machine is off-line. `GoOnlineAsync` at the machine, or `RequestOnlineAsync` from the host unless it is `EquipmentOffline` |
| `SecsTimeoutException`, T3 | no reply. A handler that threw, returned without a reply or is still busy: read the far end's log |
| Everything stops for a while | a handler blocks. Handlers run one at a time; look for `.Result`, `.Wait()`, `Thread.Sleep` and long work |

Do not lengthen T3 to cure a timeout before you know which handler was slow. T8 is the gap between two bytes
of one message and has nothing to do with a quiet link; `LinkTestInterval` has.

## Reports do not arrive

Go down this list in order:

1. `equipment.IsCommunicating`? The host has to send S1F13, or answer the machine's.
2. `equipment.IsOnline`? An off-line machine reports nothing and keeps nothing.
3. **Is the spool active?** After a lost link everything new goes behind the held messages until the host
   sends S6F23: `RequestSpooledDataAsync`. This is the most common one.
4. Is the event enabled (S2F37)? `TriggerEventAsync` returning `false` says that nobody was told.
5. Is a report linked to it (S2F35), and was each acknowledgement `Accepted`? The machine forgets
   definitions when the link is lost, unless `ResetLinkStateOnDisconnect` is `false`, so the host defines
   them after every connect.

| Answer to a definition | Cause |
|---|---|
| `ReportAlreadyDefined`, `LinkAlreadyDefined` | something of the last run is left. Disable the events and delete the reports first |
| `UnknownVariable`, `UnknownEvent`, `UnknownReport` | an identifier the machine does not have. Ask it with the namelists |

## A command is refused

`CannotPerformNow` from a machine that seems ready: a remote command needs `OnlineRemote`, and the machine is
`OnlineLocal`. `InvalidParameter`: `SendHostCommandAsync(...).Faults` names the parameter. `CompletionLater`
is a success.

A carrier action refused because "port 1 is OutOfService" or "is TransferBlocked": a load port begins out of
service, and is ready only when the machine says so. `SetServiceStatus`, then `SetTransferState`.

## Wrong or missing values

| What you see | Cause |
|---|---|
| `ObjectDisposedException` on a `SecsItem` | it was read after its message was disposed. Copy the value inside the handler |
| Nonsense numbers, or `IndexOutOfRangeException` from `FirstValue<T>` | `T` is not the item's format, or the item is empty. Look at `item.Format` and `item.Count` |
| `NotSupportedException` from `FirstValue<T>` or `GetSpan<T>` | the item is a list or text: use its children, or `GetString()` |
| Works in tests, fails with real data | an item that was kept. Only arrays of `PooledPayloadThreshold` bytes, 1024, and more are pooled; set it to 1 in tests |
| An event has the next lot's identifier | the variable was read from the machine. Give the values to `TriggerEventAsync` |
| Values under the wrong names at the host | they come in the order the host defined, not the order of the model |
| A status variable breaks after its first report | its reader returns the same `SecsItem` each time. Make a new one |

## When you ask for help

Give the versions, both ends' settings without addresses that are private, the state of all three
layers and the exchange as SML from the connect on. The first message that differs from what you
expect matters, not the last.
