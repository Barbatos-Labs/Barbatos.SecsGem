// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Tests;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGemStudio.Persistence.UnitTests;

public sealed class FolderProjectStoreTests : IDisposable
{
    private const string ScenarioPath = "scenarios/lot-start.json";
    private static readonly DateTime Old = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly string[] SampleFiles =
        ["equipment/etch-01.json", "layout.json", "messages/s1f1.sml", "project.json", ScenarioPath];

    private readonly TemporaryFolder _folder = new();
    private readonly IProjectStore _store = new ServiceCollection().AddStudioPersistence().BuildServiceProvider().GetRequiredService<IProjectStore>();

    public void Dispose() => _folder.Dispose();

    [Fact(Timeout = 15_000)]
    public async Task WhatIsSavedIsReadAgain()
    {
        var token = TestContext.Current.CancellationToken;
        var project = LotStart.Project with
        {
            Endpoints = LotStart.Project.Endpoints.Add(new Endpoint
            {
                Id = new("real"),
                Name = "A real one \"with quotes\" & <brackets>",
                Role = EndpointRole.Equipment,
                Drive = EndpointDrive.External,
                Archetype = EndpointArchetype.Stocker,
                Placement = new(0.1 + 0.2, -1e-7, 359.999),
                Definition = new EquipmentDefinition
                {
                    Variables = [new() { Id = uint.MaxValue, Name = "Largest", Format = ItemFormat.U8, Value = new NumberValue(ulong.MaxValue) }],
                    Constants = [new() { Id = 0, Name = "Flag", Format = ItemFormat.Boolean, Value = false, IsReadOnly = true }],
                    Alarms = [new() { Id = ulong.MaxValue, Text = "tab\tand line\n", IsEnabledByDefault = false }],
                    Commands = [new() { Name = "STOP", RequiresRemoteControl = false }],
                },
            }),
            Links = LotStart.Project.Links.Add(new Link
            {
                Id = new("tcp"),
                Host = new() { Endpoint = LotStart.Mes, DeviceId = 7, Mode = ConnectionMode.Passive },
                Equipment = new() { Endpoint = new("real"), DeviceId = 8, Mode = ConnectionMode.Active },
                Transport = new TcpTransport { Address = "10.0.0.7", Port = 5000 },
                Timers = new() { T3 = TimeSpan.FromTicks(1), T5 = TimeSpan.MaxValue, LinkTest = TimeSpan.Zero },
            }),
            Scenarios = LotStart.Project.Scenarios.Add(new Scenario
            {
                Id = new("odd"),
                Name = "Odd",
                Nodes =
                [
                    new()
                    {
                        Id = new("n"),
                        Type = "flow.from-the-future",
                        TypeVersion = 9,
                        IsDisabled = true,
                        Comment = "Line one\r\nline two 🙂",
                        Position = new(-0.5, 1e9),
                        Endpoint = new("gone"),
                        Parameters =
                        [
                            new("$variable", "a text"),
                            new("$$", new VariableValue("a variable")),
                            new(string.Empty, new ListValue([new GroupValue([]), new ListValue([]), 1.50m, true, string.Empty])),
                            new("group", new GroupValue([new("$variable", "still a text")])),
                        ],
                    },
                ],
                Edges = [LotStart.Join("gone.case:a.b", "n.in")],
            }),
        };

        await _store.SaveAsync(project, _folder.Path, stamp: null, cancellationToken: token);
        var read = await _store.LoadAsync(_folder.Path, token);

        Assert.Equal(project, read.Project);
        Assert.Equal(_folder.Path, read.Stamp.Location);
    }

    [Fact(Timeout = 15_000)]
    public async Task TheFilesOfSchemaOneAreRead()
    {
        var token = TestContext.Current.CancellationToken;
        var old = await _store.LoadAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "schema-1.sgs"), token);
        Assert.Equal(LotStart.Project, old.Project);

        // Saved again it is of the schema of today, and all else in it is as it was.
        await _store.SaveAsync(old.Project, _folder.Path, stamp: null, cancellationToken: token);

        foreach (var file in SampleFiles)
        {
            var was = (await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "schema-1.sgs", file), token)).ReplaceLineEndings("\n");
            Assert.Equal(was.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2", StringComparison.Ordinal), await File.ReadAllTextAsync(_folder[file], token));
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task TheFilesOfSchemaTwoAreReadAndWrittenAsTheyWere()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "schema-2.sgs");

        Assert.Equal(LotStart.WithNotes, (await _store.LoadAsync(fixture, token)).Project);

        await _store.SaveAsync(LotStart.WithNotes, _folder.Path, stamp: null, cancellationToken: token);
        Assert.Equal(SampleFiles, _folder.Files);

        foreach (var file in SampleFiles)
        {
            // Git may have given the fixture other line ends. What Studio writes has one kind.
            var written = await File.ReadAllTextAsync(_folder[file], token);
            Assert.Equal((await File.ReadAllTextAsync(Path.Combine(fixture, file), token)).ReplaceLineEndings("\n"), written);
            Assert.DoesNotContain('\r', written);
            Assert.EndsWith("\n", written, StringComparison.Ordinal);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task AProductIsAFileAndThePlanIsInTheProject()
    {
        var token = TestContext.Current.CancellationToken;
        var project = SmallFab.Project with { Plan = new() { ReleaseSeconds = 12.5m, MostLots = 3, Lots = 7, HotRate = 0.5m, MoveSeconds = 0, Seed = -4 } };

        await _store.SaveAsync(project, _folder.Path, stamp: null, cancellationToken: token);
        Assert.Equal(project, (await _store.LoadAsync(_folder.Path, token)).Project);
        Assert.Equal(["products/driver.json", "products/sensor.json"], _folder.Files.Where(path => path.StartsWith("products/", StringComparison.Ordinal)));
        Assert.Contains("\"materials\": [", File.ReadAllText(_folder["products/sensor.json"]), StringComparison.Ordinal);

        // What is not in the file is what a new one has.
        File.WriteAllText(_folder["products/driver.json"], """{ "name": "Driver", "route": [ { "name": "Saw", "machines": [ "saw-01" ] } ] }""");
        var driver = (await _store.LoadAsync(_folder.Path, token)).Project.FindProduct(SmallFab.Driver);
        Assert.Equal(new Product { Id = SmallFab.Driver, Name = "Driver", Route = [new() { Name = "Saw", Machines = [SmallFab.Saw] }] }, driver);

        // And what is gone is no file any more.
        var read = await _store.LoadAsync(_folder.Path, token);
        await _store.SaveAsync(project with { Products = [], Plan = new() }, _folder.Path, read.Stamp, cancellationToken: token);
        Assert.DoesNotContain(_folder.Files, path => path.StartsWith("products/", StringComparison.Ordinal));
        Assert.DoesNotContain("plan", File.ReadAllText(_folder["project.json"]), StringComparison.Ordinal);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("""{ "name": "P", "route": [ { "name": "Saw", "machines": [ "saw-01", "saw-01" ] } ] }""", "There are two of the machine 'saw-01'.")]
    [InlineData("""{ "name": "P", "route": [ { "machines": [] } ] }""", "name")]
    [InlineData("""{ "name": "P", "route": [ { "name": "" } ] }""", "'' is not a name")]
    [InlineData("""{ "name": "P", "route": [ { "name": "Saw", "scenario": "Not An Id" } ] }""", "'Not An Id' is not an identifier")]
    [InlineData("""{ "name": "P", "route": [ { "name": "Saw", "minutes": 1 } ] }""", "minutes")]
    [InlineData("""{ "name": "P", "lotSize": 1.5 }""", "$.lotSize")]
    public async Task AFileOfAProductThatMeansNothingIsNamed(string text, string says)
    {
        var token = TestContext.Current.CancellationToken;
        await _store.SaveAsync(SmallFab.Project, _folder.Path, stamp: null, cancellationToken: token);
        File.WriteAllText(_folder["products/driver.json"], text);

        var problem = Assert.Single((await Assert.ThrowsAsync<ProjectFormatException>(() => _store.LoadAsync(_folder.Path, token))).Problems);
        Assert.Equal("products/driver.json", problem.File);
        Assert.Contains(says, problem.Message, StringComparison.Ordinal);
    }

    [Fact(Timeout = 15_000)]
    public async Task ACustomerIsAFileOfWhatIsDifferent()
    {
        var token = TestContext.Current.CancellationToken;
        var everything = new CustomerProfile
        {
            Id = new("everything"),
            Name = "Mọi thứ",
            Endpoints =
            [
                new()
                {
                    Endpoint = LotStart.Etcher,
                    Drive = EndpointDrive.External,
                    Model = string.Empty,
                    Revision = "9",
                    Numbers = new()
                    {
                        Variables = [new(1, uint.MaxValue)],
                        Constants = [new(0, 1)],
                        Events = [new(1, 2), new(2, 1)],
                        Reports = [new(7, 8)],
                        Alarms = [new(1, ulong.MaxValue)],
                        Commands = [new("a", "A")],
                    },
                },
            ],
            Links =
            [
                new()
                {
                    Link = LotStart.Cable,
                    HostMode = ConnectionMode.Passive,
                    EquipmentMode = ConnectionMode.Active,
                    HostDeviceId = 0,
                    EquipmentDeviceId = 1,
                    Transport = new TcpTransport { Address = "10.0.0.7", Port = 5000 },
                    T3 = TimeSpan.FromSeconds(1),
                    T5 = TimeSpan.FromSeconds(2),
                    T6 = TimeSpan.FromSeconds(3),
                    T7 = TimeSpan.FromSeconds(4),
                    T8 = TimeSpan.FromSeconds(5),
                    LinkTest = TimeSpan.Zero,
                    Delay = TimeSpan.Zero,
                },
                new() { Link = new("other"), Transport = new InMemoryTransport(), LinkTest = TimeSpan.FromSeconds(1) },
            ],
            Nodes = [new() { Scenario = new("s"), Node = new("n"), IsDisabled = false, Fields = [new("gone", null), new("list", new ListValue([1])), new("$name", "x")] }],
        };
        var project = LotStart.ForTwo with { Customers = LotStart.ForTwo.Customers.Add(everything) };

        var stamp = await _store.SaveAsync(project, _folder.Path, stamp: null, cancellationToken: token);
        Assert.Equal(project, (await _store.LoadAsync(_folder.Path, token)).Project);
        Assert.Equal(["customers/acme.json", "customers/borealis.json", "customers/everything.json", .. SampleFiles], _folder.Files);

        // Nothing in it but what is different, so that whoever reads the file sees that at once.
        Assert.Equal(
            """
            {
              "name": "Borealis",
              "endpoints": {
                "etch-01": {
                  "model": "ETCH-3000B",
                  "variables": {
                    "2001": 7001
                  },
                  "events": {
                    "101": 30021
                  },
                  "commands": {
                    "START": "PP-START"
                  }
                }
              },
              "links": {
                "mes-etch-01": {
                  "timers": {
                    "t3": 120
                  }
                }
              },
              "scenarios": {
                "lot-start": {
                  "warm-up": {
                    "isDisabled": true
                  }
                }
              }
            }

            """.ReplaceLineEndings("\n"),
            await ReadAsync("customers/borealis.json"));

        // One who goes takes their file along.
        await _store.SaveAsync(project with { Customers = [LotStart.Borealis] }, _folder.Path, stamp, cancellationToken: token);
        Assert.Equal(["customers/borealis.json", .. SampleFiles], _folder.Files);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("""{ "name": "C", "links": { "a": { "isInMemory": false } } }""")]
    [InlineData("""{ "name": "C", "links": { "a": { "isInMemory": true, "tcp": { "address": "::1", "port": 1 } } } }""")]
    [InlineData("""{ "name": "C", "links": { "a": null } }""")]
    [InlineData("""{ "name": "C", "endpoints": { "a": { "events": { "one": 2 } } } }""")]
    [InlineData("""{ "name": "C", "endpoints": { "a": { "commands": { "one": null } } } }""")]
    [InlineData("""{ "name": "C", "scenarios": { "s": { "n": { "parameters": { "a": 1 }, "emptied": ["a"] } } } }""")]
    [InlineData("""{ "name": "C", "scenarios": { "s": { "n": { "parameters": { "a": null } } } } }""")]
    [InlineData("""{ "name": "C", "scenarios": { "Not An Id": {} } }""")]
    [InlineData("""{ "name": "C", "numbers": {} }""")]
    [InlineData("""{ }""")]
    public async Task AFileOfACustomerThatMeansNothingIsNamed(string text)
    {
        var token = TestContext.Current.CancellationToken;
        await SaveSampleAsync();
        Directory.CreateDirectory(_folder["customers"]);
        await File.WriteAllTextAsync(_folder["customers/c.json"], text, token);

        var error = await Assert.ThrowsAsync<ProjectFormatException>(() => _store.LoadAsync(_folder.Path, token));

        Assert.Equal("customers/c.json", Assert.Single(error.Problems).File);
    }

    [Fact(Timeout = 15_000)]
    public async Task OnlyWhatChangedIsWritten()
    {
        var stamp = await SaveSampleAsync();
        await _store.SaveAsync(LotStart.Project, _folder.Path, stamp, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Empty(Written());

        var moved = LotStart.With((Scenario scenario) => scenario with { Nodes = scenario.Nodes.Map(node => node with { Position = new(1, 1) }) });
        stamp = await _store.SaveAsync(moved, _folder.Path, stamp, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(["layout.json"], Written());

        MakeOld();
        var renamed = moved.ReplaceScenario(moved.Scenarios[0] with { Name = "Another" });
        await _store.SaveAsync(renamed, _folder.Path, stamp, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([ScenarioPath], Written());
        Assert.Equal(SampleFiles, _folder.Files);
    }

    [Fact(Timeout = 15_000)]
    public async Task AFileThatSomebodyLaidOutInAnotherWayStaysLikeThat()
    {
        var token = TestContext.Current.CancellationToken;
        await SaveSampleAsync();

        // Another line end in one, a mark in front of the next, all in one line, and a last line without an end.
        await File.WriteAllTextAsync(_folder["project.json"], (await ReadAsync("project.json")).ReplaceLineEndings("\r\n"), token);
        await File.WriteAllTextAsync(_folder["layout.json"], await ReadAsync("layout.json"), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), token);
        await File.WriteAllTextAsync(_folder[ScenarioPath], string.Concat((await ReadAsync(ScenarioPath)).Split('\n').Select(line => line.Trim())), token);
        await File.WriteAllTextAsync(_folder["messages/s1f1.sml"], "\uFEFFAreYouThere: S1F1 W .\r\n", token);
        MakeOld();

        var read = await _store.LoadAsync(_folder.Path, token);
        Assert.Equal(LotStart.Project, read.Project);
        var stamp = await _store.SaveAsync(read.Project, _folder.Path, read.Stamp, cancellationToken: token);
        Assert.Empty(Written());

        await _store.SaveAsync(read.Project with { Name = "Another" }, _folder.Path, stamp, cancellationToken: token);
        Assert.Equal(["project.json"], Written());
    }

    [Fact(Timeout = 15_000)]
    public async Task OtherLineEndsAreNoChangeThatSomebodyMade()
    {
        var token = TestContext.Current.CancellationToken;
        var stamp = await SaveSampleAsync();

        // What git does on Windows when somebody goes to another branch and back.
        foreach (var file in SampleFiles)
        {
            await File.WriteAllTextAsync(_folder[file], (await ReadAsync(file)).ReplaceLineEndings("\r\n"), token);
        }

        MakeOld();
        await _store.SaveAsync(LotStart.Project with { Name = "Another" }, _folder.Path, stamp, cancellationToken: token);
        Assert.Equal(["project.json"], Written());
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatIsTakenOutOfTheProjectIsTakenOutOfTheFolderAndNothingElseIs()
    {
        var token = TestContext.Current.CancellationToken;
        var stamp = await SaveSampleAsync();
        await File.WriteAllTextAsync(_folder["README.md"], "Notes", token);
        await File.WriteAllTextAsync(_folder["scenarios/notes.txt"], "Notes", token);
        await File.WriteAllTextAsync(_folder["scenarios/from-a-colleague.json"], """{ "name": "New" }""", token);

        await _store.SaveAsync(LotStart.Project.RemoveEndpoint(LotStart.Etcher) with { Scenarios = [], Messages = [] }, _folder.Path, stamp, cancellationToken: token);

        Assert.Equal(["README.md", "layout.json", "project.json", "scenarios/from-a-colleague.json", "scenarios/notes.txt"], _folder.Files);
        Assert.Equal("New", Assert.Single((await _store.LoadAsync(_folder.Path, token)).Project.Scenarios).Name);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("project.json")]
    [InlineData("layout.json")]
    [InlineData(ScenarioPath)]
    [InlineData("messages/s1f1.sml")]
    [InlineData("equipment/etch-01.json")]
    public async Task WhatSomebodyElseChangedIsNotWrittenOver(string file)
    {
        var token = TestContext.Current.CancellationToken;
        var stamp = await SaveSampleAsync();
        await File.AppendAllTextAsync(_folder[file], " ", token);
        MakeOld();
        var changed = LotStart.Project with { Name = "Another" };

        var conflict = await Assert.ThrowsAsync<ProjectConflictException>(() => _store.SaveAsync(changed, _folder.Path, stamp, cancellationToken: token));
        Assert.Equal([file], conflict.Files);
        Assert.Contains(file, conflict.Message, StringComparison.Ordinal);
        Assert.Empty(Written());

        stamp = await _store.SaveAsync(changed, _folder.Path, stamp, overwrite: true, token);
        Assert.Equal(new[] { file, "project.json" }.Distinct().Order(StringComparer.Ordinal), Written());
        Assert.Equal(changed, (await _store.LoadAsync(_folder.Path, token)).Project);
        await _store.SaveAsync(LotStart.Project, _folder.Path, stamp, cancellationToken: token);
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatSomebodyElseTookAwayIsNotPutBackWithoutAsking()
    {
        var token = TestContext.Current.CancellationToken;
        var stamp = await SaveSampleAsync();
        File.Delete(_folder[ScenarioPath]);

        var conflict = await Assert.ThrowsAsync<ProjectConflictException>(() => _store.SaveAsync(LotStart.Project, _folder.Path, stamp, cancellationToken: token));
        Assert.Equal([ScenarioPath], conflict.Files);

        // Both took it away, so there is nothing to ask about.
        await _store.SaveAsync(LotStart.Project with { Scenarios = [] }, _folder.Path, stamp, cancellationToken: token);
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatSomebodyElsePutThereUnderTheSameNameIsNotWrittenOver()
    {
        var token = TestContext.Current.CancellationToken;
        var stamp = await SaveSampleAsync();
        await File.WriteAllTextAsync(_folder["messages/s1f3.sml"], "S1F3 W .", token);
        var project = LotStart.Project with { Messages = LotStart.Project.Messages.Add(new() { Id = new("s1f3"), Sml = "S1F3 W <L>." }) };

        Assert.Equal(["messages/s1f3.sml"], (await Assert.ThrowsAsync<ProjectConflictException>(() => _store.SaveAsync(project, _folder.Path, stamp, cancellationToken: token))).Files);

        // The same by chance is no conflict.
        await File.WriteAllTextAsync(_folder["messages/s1f3.sml"], "S1F3 W <L>.", token);
        await _store.SaveAsync(project, _folder.Path, stamp, cancellationToken: token);
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatSomebodyElseChangedIsNotTakenAway()
    {
        var token = TestContext.Current.CancellationToken;
        var stamp = await SaveSampleAsync();
        await File.AppendAllTextAsync(_folder[ScenarioPath], " ", token);
        var project = LotStart.Project with { Scenarios = [] };

        Assert.Equal([ScenarioPath], (await Assert.ThrowsAsync<ProjectConflictException>(() => _store.SaveAsync(project, _folder.Path, stamp, cancellationToken: token))).Files);
        Assert.True(File.Exists(_folder[ScenarioPath]));

        await _store.SaveAsync(project, _folder.Path, stamp, overwrite: true, token);
        Assert.False(File.Exists(_folder[ScenarioPath]));
    }

    [Fact(Timeout = 15_000)]
    public async Task AnotherProjectIsReplacedAsAWholeOrNotAtAll()
    {
        var token = TestContext.Current.CancellationToken;
        await SaveSampleAsync();
        await File.WriteAllTextAsync(_folder["README.md"], "Notes", token);
        using var elsewhere = new TemporaryFolder();
        var next = new SimulationProject { Id = Guid.NewGuid(), Name = "Next" };
        var stamp = await _store.SaveAsync(next, elsewhere.Path, stamp: null, cancellationToken: token);

        var conflict = await Assert.ThrowsAsync<ProjectConflictException>(() => _store.SaveAsync(next, _folder.Path, stamp, cancellationToken: token));
        Assert.Equal(SampleFiles, conflict.Files);

        await _store.SaveAsync(next, _folder.Path, stamp, overwrite: true, token);
        Assert.Equal(["README.md", "layout.json", "project.json"], _folder.Files);
        Assert.Equal(next, (await _store.LoadAsync(_folder.Path, token)).Project);
    }

    [Fact(Timeout = 15_000)]
    public async Task TheSamePlaceWrittenInAnotherWayIsTheSamePlace()
    {
        var token = TestContext.Current.CancellationToken;
        var stamp = await SaveSampleAsync();
        var other = Path.Combine(_folder.Path, "scenarios", "..") + Path.DirectorySeparatorChar;

        stamp = await _store.SaveAsync(LotStart.Project with { Name = "Another" }, other, stamp, cancellationToken: token);

        Assert.Equal(_folder.Path, stamp.Location);
    }

    [Fact(Timeout = 15_000)]
    public async Task ASaveThatStoppedHalfwayKnowsItsOwnFiles()
    {
        var token = TestContext.Current.CancellationToken;
        var stamp = await SaveSampleAsync();
        var project = LotStart.Project with { Name = "Another", Messages = [new() { Id = new("s1f1"), Sml = "S1F1 W ." }] };

        // A folder with the name of the next file stops it there, on every system.
        File.Delete(_folder["project.json"]);
        Directory.CreateDirectory(_folder["project.json"]);
        await Assert.ThrowsAnyAsync<Exception>(() => _store.SaveAsync(project, _folder.Path, stamp, overwrite: true, token));
        Assert.Equal("S1F1 W .", await ReadAsync("messages/s1f1.sml"));
        Assert.DoesNotContain(_folder.Files, file => file.EndsWith(".tmp", StringComparison.Ordinal));
        Directory.Delete(_folder["project.json"]);

        // The message was written by then, and nobody else did that.
        var again = project with { Messages = [new() { Id = new("s1f1"), Sml = "S1F1 W <L>." }] };
        var conflict = await Assert.ThrowsAsync<ProjectConflictException>(() => _store.SaveAsync(again, _folder.Path, stamp, cancellationToken: token));
        Assert.Equal(["project.json"], conflict.Files);
    }

    [Fact(Timeout = 15_000)]
    public async Task ASaveThatIsNotWantedAnyMoreWritesNothing()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _store.SaveAsync(LotStart.Project, _folder.Path, stamp: null, cancellationToken: new CancellationToken(canceled: true)));
        Assert.Empty(_folder.Files);
        TestContext.Current.CancellationToken.ThrowIfCancellationRequested();
    }

    [Theory(Timeout = 15_000)]
    [InlineData("project.json", "\"schemaVersion\": 2", "\"schemaVersion\": 3", "It has schema 3 and this Studio reads up to 2.")]
    [InlineData("project.json", "\"schemaVersion\": 2,", "", "It does not say which schema it has")]
    [InlineData("project.json", "\"schemaVersion\": 2", "\"schemaVersion\": 0", "It does not say which schema it has")]
    [InlineData("project.json", "{", "<<<<<<< HEAD\n{", "Line 1")]
    [InlineData("project.json", "\"name\": \"MES\"", "\"nmae\": \"MES\"", "nmae")]
    [InlineData("project.json", "\"name\": \"MES\"", "\"name\": \"MES\", \"name\": \"SEM\"", "Line 8, $.endpoints[0].name")]
    [InlineData("project.json", "\"name\": \"MES\"", "\"name\": null", "$.endpoints[0].name")]
    [InlineData("project.json", "\"name\": \"MES\"", "\"name\": \"\"", "'' is not a name")]
    [InlineData("project.json", "\"role\": \"host\"", "\"role\": \"boss\"", "$.endpoints[0].role")]
    [InlineData("project.json", "\"role\": \"host\"", "\"role\": 0", "$.endpoints[0].role")]
    [InlineData("project.json", "\"id\": \"mes\"", "\"id\": \"MES\"", "'MES' is not an identifier")]
    [InlineData("project.json", "\"id\": \"mes\"", "\"id\": \"etch-01\"", "There are two of the endpoint 'etch-01'.")]
    [InlineData("project.json", "\"t3\": 45", "\"t3\": 1e20", "too many seconds")]
    [InlineData("project.json", "\"links\": [", "\"links\": [ null,", "There is a null in a list.")]
    [InlineData("layout.json", "\"x\": -6", "\"x\": \"left\"", "$.endpoints.mes.x")]
    [InlineData("equipment/etch-01.json", "\"value\": 12.5", "\"value\": null", "Null is not a value here.")]
    [InlineData("equipment/etch-01.json", "\"value\": 12.5", "\"value\": 1e40", "The number is too large.")]
    [InlineData("equipment/etch-01.json", "\"id\": 1001", "\"id\": -1", "$.variables[0].id")]
    [InlineData(ScenarioPath, "\"id\": \"connect\"", "\"id\": \"start\"", "There are two of the node 'start'.")]
    [InlineData(ScenarioPath, "\"from\": \"start.next\"", "\"from\": \"start\"", "'start' is not a port")]
    [InlineData(ScenarioPath, "\"command\": \"START\",", "\"command\": \"START\", \"command\": \"STOP\",", "'command' is there twice.")]
    [InlineData(ScenarioPath, "\"command\": \"START\",", "\"$comand\": \"START\",", "'$comand' means nothing here.")]
    [InlineData(ScenarioPath, "\"$variable\": \"lot\"", "\"$variable\": \"lot\", \"and\": 1", "'$variable' stands alone.")]
    [InlineData(ScenarioPath, "\"groups\": [", "\"notes\": [ { \"id\": \"n\", \"text\": \"\\u0007\" } ], \"groups\": [", "no letter")]
    [InlineData(ScenarioPath, "\"groups\": [", "\"notes\": [ { \"id\": \"n\", \"text\": \"\" }, { \"id\": \"n\", \"text\": \"\" } ], \"groups\": [", "There are two of the note 'n'.")]
    public async Task WhatCannotBeReadIsSaidWithTheFileAndThePlace(string file, string text, string instead, string says)
    {
        var token = TestContext.Current.CancellationToken;
        await SaveSampleAsync();
        var content = await ReadAsync(file);
        var place = content.IndexOf(text, StringComparison.Ordinal);
        Assert.True(place >= 0, $"{file} has no {text}.");
        await File.WriteAllTextAsync(_folder[file], content.Remove(place, text.Length).Insert(place, instead), token);

        var exception = await Assert.ThrowsAsync<ProjectFormatException>(() => _store.LoadAsync(_folder.Path, token));

        var problem = Assert.Single(exception.Problems);
        Assert.Equal(file, problem.File);
        Assert.Contains(says, problem.Message, StringComparison.Ordinal);
        Assert.Contains(problem.Message, exception.Message, StringComparison.Ordinal);
    }

    [Fact(Timeout = 15_000)]
    public async Task AllThatIsWrongIsSaidAtOnce()
    {
        var token = TestContext.Current.CancellationToken;
        await SaveSampleAsync();
        File.Delete(_folder["equipment/etch-01.json"]);
        await File.WriteAllTextAsync(_folder["layout.json"], string.Empty, token);
        await File.WriteAllTextAsync(_folder[ScenarioPath], "null", token);
        await File.WriteAllTextAsync(_folder["scenarios/Lot End.json"], """{ "name": "End" }""", token);
        await File.WriteAllBytesAsync(_folder["messages/s1f1.sml"], [0xC3, 0x28], token);

        var exception = await Assert.ThrowsAsync<ProjectFormatException>(() => _store.LoadAsync(_folder.Path, token));

        Assert.Equal(
            ["layout.json", "equipment/etch-01.json", "messages/s1f1.sml", "scenarios/Lot End.json", ScenarioPath],
            exception.Problems.Select(problem => problem.File));
    }

    [Fact(Timeout = 15_000)]
    public async Task AFolderWithoutAProjectIsSaidToBeNone()
    {
        var token = TestContext.Current.CancellationToken;

        foreach (var place in new[] { _folder.Path, _folder["nowhere"] })
        {
            Assert.Equal("project.json", Assert.Single((await Assert.ThrowsAsync<ProjectFormatException>(() => _store.LoadAsync(place, token))).Problems).File);
        }

        await Assert.ThrowsAsync<ArgumentException>(() => _store.LoadAsync(" ", token));
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatAMergeLeftPointingAtNothingIsRead()
    {
        var token = TestContext.Current.CancellationToken;
        await SaveSampleAsync();
        File.Delete(_folder["layout.json"]);
        await File.WriteAllTextAsync(
            _folder[ScenarioPath],
            """
            {
              "name": "After a merge",
              "nodes": [ { "id": "send", "type": "host.send-command", "endpoint": "gone" } ],
              "edges": [ { "from": "gone.next", "to": "send.in" } ],
              "groups": [ { "id": "g", "title": "G", "nodes": [ "send", "gone" ] } ],
              "notes": [ { "id": "a", "text": "A", "node": "gone" }, { "id": "b", "text": "B", "node": "send" } ]
            }
            """,
            token);

        var read = await _store.LoadAsync(_folder.Path, token);
        var scenario = Assert.Single(read.Project.Scenarios);

        Assert.Equal(new Id<Endpoint>("gone"), scenario.Nodes[0].Endpoint);
        Assert.Equal([LotStart.Join("gone.next", "send.in")], scenario.Edges);
        Assert.Equal([new("send")], scenario.Groups[0].Nodes);
        Assert.Equal([null, new("send")], scenario.Notes.Select(note => note.Node));
        Assert.Equal(default, read.Project.Endpoints[0].Placement);

        // Where things are is written the next time, though nobody moved them.
        await _store.SaveAsync(read.Project, _folder.Path, read.Stamp, cancellationToken: token);
        Assert.Contains("layout.json", _folder.Files);
    }

    private async Task<ProjectStamp> SaveSampleAsync()
    {
        var stamp = await _store.SaveAsync(LotStart.Project, _folder.Path, stamp: null, cancellationToken: TestContext.Current.CancellationToken);
        MakeOld();
        return stamp;
    }

    private Task<string> ReadAsync(string file) => File.ReadAllTextAsync(_folder[file], TestContext.Current.CancellationToken);

    /// <summary>Gives every file a time at which nobody wrote it, so that one that was written shows.</summary>
    private void MakeOld() => Array.ForEach(_folder.Files, file => File.SetLastWriteTimeUtc(_folder[file], Old));

    private string[] Written() => [.. _folder.Files.Where(file => File.GetLastWriteTimeUtc(_folder[file]) != Old)];
}
