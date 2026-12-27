# Barbatos.SecsGem.ProcessDefinitions

Recipe and parameter management - SECS-II **stream 19**, the messages of **SEMI E139** (RaP) - for
**.NET 8, 9 and 10**: list the process definition elements a machine has, read them and send it
new ones, and have it verify them, resolve what they refer to and delete them.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern,
> allocation-conscious SECS-II / HSMS-SS / GEM stack for .NET 8, 9 and 10.

> **Check this against the other end before you use it.** The messages are those of the
> [catalogue](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Catalog/README.md), which is not SEMI E5. Two public sources
> print the body of each but one, S19F13. What is inside an element and a container is in SEMI
> E139.1, which no public source prints. [The last section](#what-the-messages-do-not-say) says
> what that leaves open.

## Install

```
dotnet add package Barbatos.SecsGem.ProcessDefinitions
dotnet add package Barbatos.SecsGem.DataSets
```

Depends on `Barbatos.SecsGem.Hsms`, and **not on GEM**. The second package moves the containers, and
this one does not need it to build.

**Most machines do not use this.** Process programs are stream 7's, which is part of GEM and in
`Barbatos.SecsGem.Gem`; recipes of the older standard, E42, are stream 15's and in
`Barbatos.SecsGem.Recipes`. A machine that has stream 19 says so in its manual.

## In one paragraph

E139 cuts a recipe into **process definition elements**, PDEs: a recipe, the steps it refers to, the
parameters of a step. Each has an identifier that no other has, a `UID`, and a header that says what
it is. One element can refer to another, or to a group of them of which any will do. An element
never travels in a message of this stream: it goes in a **transfer container**, which stream 13
moves as a data set. Stream 19 names the container, its `TCID`, and says what became of each element
in it.

## Asking

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddProcessDefinitions()
    .AddDataSets(containers)        // an IDataSetStore: the containers this end sends
    .RunAsHostedService();
```

```csharp
var elements = provider.GetRequiredService<PdePeer>();
var dataSets = provider.GetRequiredService<DataSetPeer>();

// Which recipes for etching has the machine, and since when?
var directory = await elements.ListAsync(new PdeQuery
{
    Conditions =
    [
        new PdeCondition(PdeAttribute.Type, PdeComparison.EqualTo, "recipe"),
        new PdeCondition(PdeAttribute.Name, PdeComparison.Contains, "ETCH"),
    ],
    Attributes = [PdeAttribute.Name, PdeAttribute.CreateDate],
});

// Read one. The answer names the container, and stream 13 reads it.
var given = await elements.GetAsync([directory.Elements[0].Uid]);

if (given.ContainerId is { } containerId)
{
    var container = await dataSets.ReceiveAsync(containerId);
}

// Send one: ask, put it where stream 13 finds it, say that it is there, and hear what became of it.
elements.Reported += (_, args) => Console.WriteLine(args.Report.IsSuccessful);

if ((await elements.RequestToSendAsync(tcid, (ulong)bytes.Length)).IsGranted)
{
    containers.Put(new DataSet { Name = tcid, Content = DataSetContent.From(bytes) });
    await elements.SendAsync(tcid);
}

// Have the machine check it, with everything it refers to.
var found = await elements.VerifyAsync(new PdeVerifyRequest { Target = uid });
```

**What was refused is in the answer and is not an exception.** Each answer has a code and a text, for
the whole or for each element, and an `IsSuccessful`. An exception means that the reply could not be
read, says nothing about an element that was asked about, or did not come.

## Answering

A machine has elements and does things with them. A host that keeps the recipes of a fab has some
too, and a machine may ask it for them.

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddPdeLibrary(provider => new EtcherElements(...))         // IPdeLibrary: either end
    .AddPdeExecutor(provider => new EtcherVerification(...))    // IPdeExecutor: a machine
    .AddDataSets(containers)
    .RunAsHostedService();
```

| Message | Asks | Of |
| --- | --- | --- |
| S19F1 | which elements meet these conditions | `IPdeLibrary.ListAsync` |
| S19F3 | delete these | `IPdeExecutor.DeleteAsync` |
| S19F5 | the headers of these | `IPdeLibrary.GetHeadersAsync` |
| S19F7 | these | `IPdeLibrary.GetAsync` |
| S19F9 | may I send this container | `IPdeLibrary.AllowAsync` |
| S19F11 | read this container | `IPdeLibrary.TakeAsync` |
| S19F13 | this became of your container | the event `Reported` |
| S19F15 | what do its references stand for | `IPdeExecutor.ResolveAsync` |
| S19F17 | is it all right | `IPdeExecutor.VerifyAsync` |
| S19F19 | may I send a long message | answered from the connection's limit |

- **There is no store here.** To read a name or a reference out of an element, one has to know its
  XML. `PdeQuery.Answer` does the part that needs none of it: it applies the conditions of a
  directory to a list of descriptions.
- **`TakeAsync` can take its time.** It is called after S19F12 is on its way, and what it returns is
  sent as S19F13 when it is done. If it throws, the other end is told that it failed.
- **Every element is answered for.** The reply has them in the order they were asked about, and one
  the application said nothing about is an error.
- **A message that cannot be read is refused**, with the code there is for it, and nothing of it is
  handed on. One identifier in a list that cannot be read refuses the list: nothing is deleted.

The sample's `ElementLibrary` is both interfaces over `Barbatos.SecsGem.DataSets`, with a container
of its own making.

## What the messages do not say

Each of these is what this library does, and none of it is in a public source:

- **How a container gets from one end to the other after S19F6 and F8.** One source says that it is
  "sent in a stream 13 transfer container". Here whoever asked opens the data set under the `TCID`,
  which is what the same source says for S19F11.
- **What `SENDRESULT` means.** "Overall success or failure", and no source has a table. It is
  `null`, nought or whatever came, and the code of each element says the rest.
- **Which S19F13 is right.** One source prints the container and the result in front of the list,
  and one prints the list alone. The first is what is sent, and both are read.
- **What a condition means where the element does not have the attribute.** It is not met. Text is
  compared by its characters, upper and lower case apart, and two values that have no order between
  them are a bad filter.
- **`VERIFYRSPSTAT` 2.** The sources give it the same words as 4. It is called `MapNotFound` here,
  after `RESPDESTAT`, whose first codes are the same.

A `STATUSTXT` is cut at eighty characters, which both sources give as its limit. Identifiers are
compared without regard to case, because they are GUIDs.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.ProcessDefinitions/API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

The public API may still change while the version is 0.x. What each version brings is in the
[changelog](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/CHANGELOG.md).
