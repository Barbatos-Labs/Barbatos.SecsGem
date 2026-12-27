# SecsGemStudio

A Windows application that shows how a host and its machines talk SECS/GEM: the factory from above, the
messages on their links, and a graph that says what happens when. It runs the real protocol, because it is
built on the projects under [`src/`](../../src) and not on their packages, so nothing has to be released
first.

[`DESIGN.md`](DESIGN.md) is the design, in Vietnamese: the layers, the data, the scene, the graph, the agent and
the plan in phases.

**There is no application yet.** What is here is phase 0: five questions that had to be answered before one
is designed in detail. The code under `spikes/` is thrown away afterwards; what it found is below.

```
dotnet build apps/SecsGemStudio/SecsGemStudio.slnx
```

It compiles on Linux as well, and the window runs on Windows only. Nothing under `apps/` is packed: see
[`apps/Directory.Build.props`](../Directory.Build.props). The libraries' solution does not contain it, and
[its workflow](../../.github/workflows/secsgemstudio.yml) is its own.

## Phase 0

| | Question | Project | Answer |
| --- | --- | --- | --- |
| 1 | Do a host and its machines run in one process, each session in a container of its own, and find each other again after the cable was pulled? | `Cable` | Yes |
| 2 | Does a trace taken at the cable know which node sent a frame, and which request a reply answers? | `Cable` | Yes |
| 3 | Does `Viewport3D` carry 50 machines and 128 messages at 60 FPS, with 8 ms of the window's thread? | `Desktop` | The thread, yes. The frame rate has to be measured on an office machine |
| 4 | Does an agent reach a server inside the running application? | `Mcp`, `Mcp.Bridge`, `Mcp.Check` | Yes |
| 5 | Does Nodify carry 200 nodes with typed ports? | `Desktop` | Yes |

```
dotnet run --project apps/SecsGemStudio/spikes/Cable
dotnet run --project apps/SecsGemStudio/spikes/Mcp.Check
```

Each ends with `OK`. `Cable` takes `--machines`, `--branches` and `--speed`; with `--wrong-node` it has to
fail.

### Measuring the window

On Windows, with the window left in front for about 45 seconds:

```
dotnet run --project apps/SecsGemStudio/spikes/Desktop -c Release -- --measure --out .
```

It writes `phase0-report.md` and two pictures. Question 3 is answered when the first two rows show 60 FPS on
render tier 2. Without `--measure` it is a window to try by hand: the wheel zooms, the middle button pans, a
double click goes to a machine, and a connection is drawn from port to port.

What the build machine says, which has four processors and no graphics card:

| What | FPS | Thread busy, median | Thread busy, 95 of 100 |
| --- | --- | --- | --- |
| Scene, 50 machines, 128 packets | 48.2 | 0.22 ms | 0.28 ms |
| The same, and the camera moving | 52.1 | 0.33 ms | 0.45 ms |
| Graph, 200 nodes, moving over it at zoom 0.8 | 42.1 | 0.60 ms | 0.89 ms |
| Graph, zooming in and out | 40.3 | 0.66 ms | 1.00 ms |
| Graph, 25 nodes moving with their connections | 33.1 | 1.96 ms | 2.58 ms |
| Scene, while an agent asks | 47.9 | 0.20 ms | 0.24 ms |

The thread is far from its 8 ms, so what holds the frames back there is outside it. The missing graphics card
is the likely reason, and an office machine will tell.

## What it found

**The protocol**

- `HsmsConnection` writes one frame and flushes it, on the flow of whoever sends. A tap in the transport's
  `PipeWriter` therefore sees whole frames, and an `AsyncLocal` says which node is running.
- Replies are matched by system bytes, by cable **and by direction**. This library begins at a random number,
  so two ends of it practically never use the same one, and a test between them does not notice a match
  without the direction. Two ends that both count from one collide at once.
- One clock for all containers, up to 200 times as fast. At 500 the links break: T6 is ten milliseconds then.
- `MessageHeader` could not be compared or hashed, so a record with a header in it threw. It can since
  chapter 178.

**The window**

- Its own projection agrees with WPF's to the thousandth of a pixel, so labels and picking need no 3D hit
  test. Picking tests the box around each machine rather than the floor, because a machine has a height.
- On a screen smaller than the window, WPF centres the size that was asked for and leaves a part of the window
  beside the screen. The window here is fitted to the work area by hand.
- `Barbatos.Wpf.Core` hosts the window, and starts no hosted service. The MCP server is started by hand.
- Opening 200 nodes takes about a second there, once. A large scenario wants a sign that it is loading.

**Nodify 7.3**

- `ConnectionCompletedCommand` is documented to pass a `Tuple` and passes a `ValueTuple`. A handler that
  matches the first does nothing, and says nothing.
- By default the first click into the editor moves the view to the first node, and the line that was being
  drawn ends somewhere else. `AutoFocusFirstElement` and `AutoPanOnNodeFocus` are off here.

**The agent**

- `ModelContextProtocol.Core` 2.4.1, which `Barbatos.Wpf.Core` brings, has the server as well. A server for
  each connection, on a pipe that only its own user can open.
- The bridge knows nothing of the protocol. Without the application it says so on stderr and ends, and stdout
  stays clean.
- Claude Code listed the tool and called it through the bridge.
