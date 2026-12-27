// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Objects;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>What crosses the wire, held against the catalogue and against what was meant.</summary>
public sealed class RecipeWireTests
{
    private static readonly RecipeReply Refusal = RecipeReply.Refused(new ServiceError(ServiceErrorCodes.RecipeSpecificationError, "No."));

    [Fact(Timeout = 15_000)]
    public async Task Namespace_services_go_there_and_back_as_the_catalogue_has_them()
    {
        var token = TestContext.Current.CancellationToken;
        var service = new Namespaces
        {
            Contents = new RecipeContents
            {
                Generic = new RecipeSection { Name = "Generic", Attributes = [new RecipeAttribute("Author", "me")] },
                Body = RecipeBody.From([1, 2]),
                AgentSpecific = [new RecipeSection { Name = "ASDS", Attributes = [new RecipeAttribute("Tool", "T1")] }],
            },
            Descriptors = [[new RecipeDescriptor { Name = "BodyDesc", Time = "2026122608150000", Length = 7 }, new RecipeDescriptor { Name = "GenDesc" }], []],
        };
        await using var pair = await RecipePair.OpenAsync(new RecipePair.Setup { Namespaces = service });
        var host = pair.Host;

        for (var pass = 0; pass < 2; pass++)
        {
            var isSuccessful = pass == 0;

            Check(await host.ChangeNamespaceAsync("DEV", RecipeNamespaceCommand.Create, token), "Create DEV");
            Check(await host.ChangeNamespaceAsync("DEV", RecipeNamespaceCommand.Delete, token), "Delete DEV");
            Check(await host.RenameNamespaceAsync("DEV", "PROD", token), "DEV is PROD");

            var space = await host.GetSpaceAsync("PROD", token);
            Check(space.Reply, "space of PROD");
            Assert.Equal(5_000_000_000u, space.Bytes);

            var status = await host.GetStatusAsync("PROD>R1", token);
            Check(status.Reply, "status of PROD>R1");
            Assert.Equal((RecipeStatus.Protected, "3"), (status.Status, status.Version));

            var version = await host.GetVersionAsync("PROD", "ETCH", "R1", "A1", token);
            Check(version.Reply, "version of PROD ETCH R1 for A1");
            Assert.Equal(("A1", "4"), (version.Agent, version.Version));

            var recipe = Make.Recipe("PROD>R1", "ab", new RecipeAttribute("Author", "me"), new RecipeAttribute("Steps", SecsItem.L(SecsItem.U1(1), SecsItem.U1(2))));
            Check(await host.SaveAsync(recipe, isUpdate: false, token), "create PROD>R1 [Author=me,Steps=L2] text 6162");
            Check(await host.SaveAsync(recipe, isUpdate: true, token), "update PROD>R1 [Author=me,Steps=L2] text 6162");

            var stored = await host.StoreAsync("PROD>R1", RecipeSectionCode.All, service.Contents, token);
            Check(stored.Reply, "store All of PROD>R1: Generic(Author=me) bytes 0102 ASDS(Tool=T1);");
            Assert.Equal(RecipeSectionCode.All, stored.Sections);

            var retrieved = await host.RetrieveAsync("PROD>R1", RecipeSectionCode.All, token);
            Check(retrieved.Reply, "retrieve All of PROD>R1");
            Assert.Equal("Generic(Author=me) bytes 0102 ASDS(Tool=T1);", retrieved.Contents!.Print());

            Check(await host.RenameAsync("PROD>R1", "R2", isCopy: false, token), "rename PROD>R1 to R2");
            Check(await host.RenameAsync("PROD>R1", "R3", isCopy: true, token), "copy PROD>R1 to R3");

            var acted = await host.ActAsync(
                new RecipeAction { Command = RecipeCommand.Certify, Namespace = "PROD", OperationId = 77, Agent = "A1", RecipeIds = ["R1", "R2"] },
                token);
            Check(acted.Reply, "Certify R1,R2 of PROD for A1 as 77");
            Assert.Equal(("A1", 77u), (acted.Agent, acted.LinkId));

            var described = await host.DescribeAsync("PROD", ["R1", "R2"], token);
            Check(described.Reply, "describe R1,R2 of PROD");
            Assert.Equal([2, 0], described.Recipes.Select(static one => one.Count));
            Assert.Equal(("BodyDesc", "2026122608150000", 7ul), (described.Recipes[0][0].Name, described.Recipes[0][0].Time, described.Recipes[0][0].Length));
            Assert.Null(described.Recipes[0][1].Length);

            Check(
                await host.UpdateParametersAsync("PROD", "A1", [new RecipeParameter("Time", SecsItem.U1(9)) { Rule = "1..10" }], token),
                "parameters of PROD for A1: Time=U1:9 1..10");

            service.Reply = Refusal;

            void Check(RecipeReply reply, string asked)
            {
                Assert.Equal(asked, service.Seen.Last());
                Assert.Equal(isSuccessful, reply.IsSuccessful);
                Assert.Equal(isSuccessful ? "Successful" : "CannotPerform: 21 No.", reply.ToString());
            }
        }

        AssertWitness(pair, Enumerable.Range(3, 24));
    }

    [Fact(Timeout = 15_000)]
    public async Task What_a_host_has_a_machine_do_goes_there_and_back_as_the_catalogue_has_it()
    {
        var token = TestContext.Current.CancellationToken;
        var machine = new Machine();
        await using var pair = await RecipePair.OpenAsync(new RecipePair.Setup { Executor = machine, Large = machine });
        var host = pair.Host;

        for (var pass = 0; pass < 2; pass++)
        {
            var isSuccessful = pass == 0;

            var downloaded = await host.DownloadAsync(Make.Recipe("R1", "ab", new RecipeAttribute("Author", "me")), mayOverwrite: true, token);
            Check(downloaded.Reply, "download R1 [Author=me] text 6162 over");
            Assert.Equal(("M1", "Slot=U1:4"), (downloaded.RecipeId, downloaded.Attributes.Print()));

            await host.DownloadAsync(Make.Recipe("R1", "ab"), mayOverwrite: false, token);
            Assert.Equal("download R1 [] text 6162", machine.Seen.Last());

            var verified = await host.VerifyAsync(new RecipeVerifyRequest { OperationId = 5, Executor = "E1", RecipeIds = ["R1", "R2"] }, token);
            Check(verified.Reply, "verify R1,R2 on E1 as 5");
            Assert.Equal((5u, "R2", "Steps=U1:9"), (verified.LinkId, verified.RecipeId, verified.Attributes.Print()));

            var uploaded = await host.UploadAsync("PROD>R1", token);
            Check(uploaded.Reply, "upload PROD>R1");
            Assert.Equal(isSuccessful ? "PROD>R1 [Author=me] bytes 010203" : null, uploaded.Recipe?.Print());

            Check(
                await host.SelectAsync("E1", [Make.Selection("R1", new RecipeParameter("Time", SecsItem.U1(9))), Make.Selection("R2")], token),
                "select R1(Time=U1:9),R2() on E1");
            Check(await host.RemoveAsync("E1", RecipeRemoval.Delete, ["R1"], token), "Delete R1 on E1");
            Check(await host.RemoveAsync("E1", RecipeRemoval.Deselect, ["R1", "R2"], token), "Deselect R1,R2 on E1");

            machine.LargeReply = LargeRecipeAcknowledgement.WillBePerformed;
            Assert.Equal(LargeRecipeAcknowledgement.WillBePerformed, await host.OfferLargeAsync("PROD>BIG", mayOverwrite: true, token));
            Assert.Equal("offer PROD>BIG over", machine.Seen.Last());
            machine.LargeReply = LargeRecipeAcknowledgement.NotFound;
            Assert.Equal(LargeRecipeAcknowledgement.NotFound, await host.RequestLargeAsync("PROD>BIG", token));
            Assert.Equal("request PROD>BIG", machine.Seen.Last());

            machine.Reply = Refusal;

            void Check(RecipeReply reply, string asked)
            {
                Assert.Equal(asked, machine.Seen.Last());
                Assert.Equal(isSuccessful ? "Successful" : "CannotPerform: 21 No.", reply.ToString());
            }
        }

        AssertWitness(pair, Enumerable.Range(27, 10).Concat([49, 50, 51, 52]));
    }

    [Fact(Timeout = 15_000)]
    public async Task Reports_go_there_as_the_catalogue_has_them()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await RecipePair.OpenAsync(new RecipePair.Setup { MaxMessageLength = 5_000 });

        Assert.True(await pair.Machine.NotifyAsync(
            new RecipeNotification
            {
                OperationId = 3,
                LinkId = 5,
                Specification = "PROD>R1",
                Change = RecipeChange.Verified,
                Attributes = [new RecipeAttribute("Steps", SecsItem.U1(9))],
                Reply = Refusal,
            },
            token));

        var said = Assert.Single(pair.Notified);
        Assert.Equal((3u, 5u, "PROD>R1", RecipeChange.Verified), (said.OperationId, said.LinkId, said.Specification, said.Change));
        Assert.Equal(("Steps=U1:9", "CannotPerform: 21 No."), (said.Attributes.Print(), said.Reply.ToString()));

        await pair.Machine.SendVerificationAsync("PROD>R1", "M1", Refusal, token);

        var verified = Assert.Single(pair.Verified);
        Assert.Equal(("PROD>R1", "M1", "CannotPerform: 21 No."), (verified.Specification, verified.RecipeId, verified.Reply.ToString()));

        Assert.Equal(RecipeGrant.Granted, await pair.Host.InquireAsync("PROD>R1", 5_000, token));
        Assert.Equal(RecipeGrant.NoSpace, await pair.Host.InquireAsync("PROD>R1", 5_001, token));
        Assert.Equal(RecipeGrant.NoSpace, await pair.Host.InquireAsync("PROD>R1", 5_000_000_000, token));

        AssertWitness(pair, [1, 2, 25, 26, 53, 54]);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_code_with_no_name_comes_through_as_it_is_and_is_not_a_yes()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await RecipePair.OpenAsync(new RecipePair.Setup
        {
            Script = static (function, _) => function switch
            {
                1 => SecsItem.B(9),
                9 => SecsItem.L(SecsItem.U1(7), SecsItem.A("1"), Reply(0)),
                49 => SecsItem.B(9),
                _ => Reply(9),
            },
        });

        var reply = await pair.Host.ChangeNamespaceAsync("DEV", RecipeNamespaceCommand.Create, token);

        Assert.Equal((RecipeAcknowledgement)9, reply.Acknowledgement);
        Assert.False(reply.IsSuccessful);
        Assert.Equal((RecipeGrant)9, await pair.Host.InquireAsync("R", 1, token));
        Assert.Equal((RecipeStatus)7, (await pair.Host.GetStatusAsync("R", token)).Status);
        Assert.Equal((LargeRecipeAcknowledgement)9, await pair.Host.OfferLargeAsync("R", false, token));
    }

    // ------------------------------------------------------------------ what cannot be read, asked

    public static TheoryData<int, SecsItem?, string> Unreadable => new()
    {
        { 3, null, "The message" },
        { 3, L(A("N")), "The message" },
        { 3, L(U1(1), U1(1)), "RMNSSPEC" },
        { 3, L(A("N"), U1(2)), "RMNSCMD" },
        { 3, L(A("N"), SecsItem.U1()), "RMNSCMD" },
        { 3, L(A("N"), U1(1), U1(1)), "The message" },
        { 3, L(A("N"), SecsItem.U1(1, 5)), "RMNSCMD" },
        { 5, L(A("N"), U1(1)), "RMNEWNS" },
        { 7, U1(1), "OBJSPEC" },
        { 7, null, "OBJSPEC" },
        { 9, L(A("R")), "RCPSPEC" },
        { 11, L(A("N"), U1(1), A("R"), A("A")), "RCPCLASS" },
        { 11, L(A("N"), A("C"), U1(1), A("A")), "RCPNAME" },
        { 11, L(A("N"), A("C"), A("R"), U1(1)), "AGENT" },
        { 13, L(U1(1), U1(1), A("R"), L(), A("x")), "RCPUPDT" },
        { 13, L(U1(1), Yes(), U1(1), L(), A("x")), "RCPSPEC" },
        { 13, L(U1(1), Yes(), A("R"), A("x"), A("x")), "RCPATTRID" },
        { 13, L(U1(1), Yes(), A("R"), L(L(A("k"), A("v")), L(A("k"))), A("x")), "RCPATTRID" },
        { 13, L(U1(1), Yes(), A("R"), L(L(U1(1), A("v"))), A("x")), "RCPATTRID" },
        { 13, L(U1(1), Yes(), A("R"), L(), U1(1)), "RCPBODY" },
        { 13, L(U1(1), Yes(), A("R"), L(), L()), "RCPBODY" },
        { 15, L(U1(1), A("R"), B(2), L(L())), "RCPSECCODE" },
        { 15, L(U1(1), A("R"), B(2), L(L(A("G"), L()))), "RCPSECCODE" },
        { 15, L(U1(1), A("R"), B(1), A("x")), "RCPSECNM" },
        { 15, L(U1(1), A("R"), B(1), L(L())), "RCPSECNM" },
        { 15, L(U1(1), A("R"), B(1), L(L(A("G")))), "RCPSECNM" },
        { 15, L(U1(1), A("R"), B(1), L(L(A("G"), L()), A("x"))), "RCPBODY" },
        { 15, L(U1(1), A("R"), B(3), L(L(A("G"), L()))), "RCPBODY" },
        { 15, L(U1(1), A("R"), B(3), L(L(A("G"), L()), U1(1))), "RCPSECNM" },
        { 15, L(U1(1), A("R"), B(3), L(L(A("G"), L()), A("x"), L())), "RCPSECNM" },
        { 15, L(U1(1), A("R"), B(4), L(L())), "RCPSECNM" },
        { 15, L(U1(1), A("R"), B(8), L(L(), A(""), L(L(A("S"), L()), L(A("T"), L())))), "RCPSECNM" },
        { 15, L(U1(1), A("R"), B(7), L(L(A("G"), L()), A("x"), L(L(A("S"), A("x"))))), "RCPSECNM" },
        { 15, L(U1(1), A("R"), B(7), L(L(A("G"), L()), A("x"), L(), L())), "RCPSECNM" },
        { 17, L(A("R"), B(5)), "RCPSECCODE" },
        { 19, L(A("R"), U1(1), A("S")), "RCPRENAME" },
        { 19, L(A("R"), Yes(), U1(1)), "RCPNEWID" },
        { 21, L(U1(1), U1(6), A("N"), U1(1), A("A"), L()), "RCPCMD" },
        { 21, L(U1(1), U1(5), A("N"), A("1"), A("A"), L()), "OPID" },
        { 21, L(U1(1), U1(5), A("N"), SecsItem.U8(4294967297), A("A"), L()), "OPID" },
        { 21, L(U1(1), U1(5), A("N"), U1(1), A("A"), A("R")), "RCPID" },
        { 21, L(U1(1), U1(5), A("N"), U1(1), A("A"), L(A("R"), U1(1))), "RCPID" },
        { 23, L(U1(1), U1(1), L()), "OBJSPEC" },
        { 23, L(U1(1), A("N"), A("R")), "RCPID" },
        { 25, L(U1(1), A("N"), A("A"), A("x")), "RCPPARNM" },
        { 25, L(U1(1), A("N"), A("A"), L(L(A("k"), A("v")))), "RCPPARNM" },
        { 25, L(U1(1), A("N"), A("A"), L(L(A("k"), L(), A("")))), "RCPPARNM" },
        { 25, L(U1(1), A("N"), A("A"), L(L(A("k"), A("v"), U1(1)))), "RCPPARNM" },
        { 27, L(U1(1), U1(1), A("R"), L(), A("x")), "RCPOWCODE" },
        { 27, L(U1(1), Yes(), A("R"), L(), SecsItem.U4(1)), "RCPBODY" },
        { 29, L(U1(1), A("x"), A("E"), L()), "OPID" },
        { 29, L(U1(1), U1(1), U1(1), L()), "RESPEC" },
        { 29, L(U1(1), U1(1), A("E"), A("R")), "RCPID" },
        { 31, L(), "RCPSPEC" },
        { 33, L(U1(1), U1(1), L()), "RESPEC" },
        { 33, L(U1(1), A("E"), A("R")), "RCPID" },
        { 33, L(U1(1), A("E"), L(L(A("R"), L()), A("S"))), "RCPID" },
        { 33, L(U1(1), A("E"), L(L(A("R"), L(L(A("k"), L()))))), "RCPID" },
        { 33, L(U1(1), A("E"), L(L(A("R"), L(L(A("k"), A("v"), A("")))))), "RCPID" },
        { 35, L(U1(1), A("E"), U1(2), L(A("R"))), "RCPDEL" },
        { 35, L(U1(1), A("E"), SecsItem.U1(), L(A("R"))), "RCPDEL" },
        { 35, L(U1(1), A("E"), U1(0), L(A("R"), U1(1))), "RCPID" },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Unreadable))]
    public async Task What_cannot_be_read_is_refused_and_reaches_nobody(int function, SecsItem? body, string field)
    {
        var token = TestContext.Current.CancellationToken;
        var (service, machine) = (new Namespaces(), new Machine());
        await using var pair = await RecipePair.OpenAsync(new RecipePair.Setup { Namespaces = service, Executor = machine });

        using var reply = await pair.SendAsync((byte)function, body, token);

        // How it went is the whole answer, or the last field of it.
        var answer = reply.Item![0].IsList || reply.Item.Count > 2 || reply.Item[1] is { IsList: true, Count: 2 } && !reply.Item[1][0].IsList ? reply.Item[^1] : reply.Item;

        Assert.Equal(1, answer[0].FirstValue<byte>());
        Assert.Equal(12u, answer[1][0][0].FirstValue<uint>());
        Assert.Equal($"{field} could not be read.", answer[1][0][1].GetString());
        Assert.Empty(service.Seen);
        Assert.Empty(machine.Seen);
        Assert.Single(pair.MachineLog.From(LogLevel.Warning));
        Assert.DoesNotContain(pair.Witness.Mismatches, one => one.Contains($"F{function + 1}:", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_command_with_no_name_is_refused_by_its_number()
    {
        var token = TestContext.Current.CancellationToken;
        var service = new Namespaces();
        await using var pair = await RecipePair.OpenAsync(new RecipePair.Setup { Namespaces = service });

        using var reply = await pair.SendAsync(21, L(U1(1), U1(200), A("N"), U1(1), A("A"), L(A("R"))), token);

        Assert.Equal(("A", 200, 1), (reply.Item![0].GetString(), reply.Item[2].FirstValue<byte>(), reply.Item[3][0].FirstValue<byte>()));
        Assert.Empty(service.Seen);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_cannot_be_read_where_there_is_no_room_to_say_why()
    {
        var token = TestContext.Current.CancellationToken;
        var machine = new Machine();
        await using var pair = await RecipePair.OpenAsync(new RecipePair.Setup { Executor = machine, Large = machine });

        await Refused(49, L(A("R")), 4);
        await Refused(49, L(U1(1), Yes()), 4);
        await Refused(49, L(A("R"), U1(1)), 4);
        await Refused(51, L(A("R")), 4);
        await Refused(1, L(U1(1), A("R")), 1);
        await Refused(1, L(U1(1), U1(1), U1(1)), 1);
        await Refused(1, L(U1(1), A("R"), A("1")), 1);
        Assert.Empty(machine.Seen);

        async Task Refused(byte function, SecsItem body, byte code)
        {
            using var reply = await pair.SendAsync(function, body, token);
            Assert.Equal(code, reply.Item!.FirstValue<byte>());
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_report_that_cannot_be_read_raises_nothing()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await RecipePair.OpenAsync();

        foreach (var body in new[]
        {
            null,
            L(U1(1), SecsItem.U1(), U1(0), A("R"), U1(1), L(), Reply(0)),
            L(U1(1), U1(1), A("0"), A("R"), U1(1), L(), Reply(0)),
            L(U1(1), U1(1), U1(0), U1(1), U1(1), L(), Reply(0)),
            L(U1(1), U1(1), U1(0), A("R"), A("1"), L(), Reply(0)),
            L(U1(1), U1(1), U1(0), A("R"), U1(1), A(""), Reply(0)),
            L(U1(1), U1(1), U1(0), A("R"), U1(1), L(), U1(0)),
        })
        {
            using var reply = await RecipePair.SendAsync(pair.MachineLink, 6, 25, body, token);
            Assert.Equal(1, reply.Item!.FirstValue<byte>());
        }

        foreach (var body in new[] { null, L(U1(1), A("R"), Reply(0)), L(A("R"), U1(1), Reply(0)), L(A("R"), A("R"), L()) })
        {
            using var reply = await RecipePair.SendAsync(pair.MachineLink, 15, 53, body, token);
            Assert.Null(reply.Item);
        }

        Assert.Empty(pair.Notified);
        Assert.Empty(pair.Verified);
        Assert.Equal(11, pair.HostLog.From(LogLevel.Warning).Count);

        // What the message's own number is makes no difference to anything here.
        using var numbered = await RecipePair.SendAsync(pair.MachineLink, 6, 25, L(A("mine"), U1(1), U1(0), A("R"), SecsItem.U4(300), L(), Reply(0)), token);
        Assert.Equal(0, numbered.Item!.FirstValue<byte>());
        Assert.Equal((RecipeChange)300, Assert.Single(pair.Notified).Change);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_handler_that_fails_is_answered_for()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await RecipePair.OpenAsync();
        pair.Host.Notified += static (_, _) => throw new InvalidOperationException("Broken.");
        pair.Host.Verified += static (_, _) => throw new InvalidOperationException("Broken.");

        Assert.False(await pair.Machine.NotifyAsync(new RecipeNotification { Specification = "R", Change = RecipeChange.Deleted }, token));
        await pair.Machine.SendVerificationAsync("R", "R", RecipeReply.Successful, token);

        Assert.Equal(2, pair.HostLog.From(LogLevel.Error).Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_fails_is_answered_for()
    {
        var token = TestContext.Current.CancellationToken;
        var (service, machine) = (new Namespaces { Fails = true }, new Machine { Fails = true });
        await using var pair = await RecipePair.OpenAsync(new RecipePair.Setup { Namespaces = service, Executor = machine, Large = machine });

        Assert.Equal("CannotPerform: 32770 It failed.", (await pair.Host.ChangeNamespaceAsync("N", RecipeNamespaceCommand.Create, token)).ToString());

        var status = await pair.Host.GetStatusAsync("R", token);
        Assert.Equal("CannotPerform: 32770 It failed.", status.Reply.ToString());
        Assert.Null(status.Status);
        Assert.Null((await pair.Host.GetSpaceAsync("N", token)).Bytes);
        Assert.Equal("A1", (await pair.Host.GetVersionAsync("N", "C", "R", "A1", token)).Agent);
        Assert.Null((await pair.Host.RetrieveAsync("R", RecipeSectionCode.Generic, token)).Contents);
        Assert.Equal(RecipeSectionCode.Generic, (await pair.Host.StoreAsync("R", RecipeSectionCode.Generic, new RecipeContents { Generic = new RecipeSection { Name = "G" } }, token)).Sections);
        Assert.Empty((await pair.Host.DescribeAsync("N", ["R"], token)).Recipes);
        Assert.False((await pair.Host.ActAsync(new RecipeAction { Command = RecipeCommand.Link, Namespace = "N", Agent = "A1", RecipeIds = ["R"] }, token)).Reply.IsSuccessful);

        Assert.False((await pair.Host.VerifyAsync(new RecipeVerifyRequest { OperationId = 8, RecipeIds = ["R"] }, token)).Reply.IsSuccessful);
        Assert.Null((await pair.Host.UploadAsync("R", token)).Recipe);
        Assert.Equal(LargeRecipeAcknowledgement.Unspecified, await pair.Host.OfferLargeAsync("R", false, token));

        Assert.Equal(11, pair.MachineLog.From(LogLevel.Error).Count);
        Assert.Empty(pair.Witness.Mismatches);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_machine_that_cannot_move_large_recipes_says_so()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await RecipePair.OpenAsync();

        Assert.Equal(LargeRecipeAcknowledgement.Unspecified, await pair.Host.OfferLargeAsync("R", true, token));
        Assert.Equal(LargeRecipeAcknowledgement.Unspecified, await pair.Host.RequestLargeAsync("R", token));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_end_that_was_given_nothing_only_asks()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await RecipePair.OpenAsync();
        var bare = new RecipePeer(pair.MachineLink);

        // Handed over by hand: a router that was built from what the end answers never gets here.
        var routes = new SecsMessageRouterBuilder();
        Exception? first = null, second = null;
        routes.OnPrimary(15, 3, async (transaction, _) =>
        {
            first = await Record.ExceptionAsync(async () => await bare.HandleAsync(transaction, token));
            using var reply = new SecsMessage(15, 4, replyExpected: false) { Item = Reply(0) };
            await transaction.ReplyAsync(reply, token);
        });
        routes.OnPrimary(15, 27, async (transaction, _) =>
        {
            second = await Record.ExceptionAsync(async () => await bare.HandleAsync(transaction, token));
            using var reply = new SecsMessage(15, 28, replyExpected: false) { Item = L(A(""), L(), Reply(0)) };
            await transaction.ReplyAsync(reply, token);
        });
        routes.OnPrimary(15, 37, async (transaction, _) =>
        {
            await new RecipePeer(pair.MachineLink, logger: pair.MachineLog).HandleAsync(transaction, token);
            using var reply = new SecsMessage(15, 38, replyExpected: false) { Item = Reply(4) };
            await transaction.ReplyAsync(reply, token);
        });

        var (active, passive) = InMemorySecsTransport.CreatePair();
        await using var one = active;
        await using var other = passive;
        await using var host = new HsmsConnection(new SecsGemOptions(), active, new SecsMessageRouterBuilder().Build());
        await using var machine = new HsmsConnection(new SecsGemOptions(), passive, routes.Build());
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        var running = Task.WhenAll(host.RunAsync(stop.Token), machine.RunAsync(stop.Token));
        await RecipePair.WaitUntilAsync(() => host.IsSelected && machine.IsSelected, "both ends to be selected");

        var peer = new RecipePeer(host);
        await peer.ChangeNamespaceAsync("N", RecipeNamespaceCommand.Create, token);
        await peer.DownloadAsync(Make.Recipe("R"), false, token);
        using var approved = await RecipePair.SendAsync(host, 15, 37, null, token);

        Assert.Contains("namespaces", Assert.IsType<InvalidOperationException>(first).Message, StringComparison.Ordinal);
        Assert.Contains("executor", Assert.IsType<InvalidOperationException>(second).Message, StringComparison.Ordinal);
        Assert.Contains("S15F37", Assert.Single(pair.MachineLog.From(LogLevel.Warning)), StringComparison.Ordinal);

        await stop.CancelAsync();
        await running;
    }

    [Fact(Timeout = 15_000)]
    public async Task A_primary_that_wants_no_answer_gets_none()
    {
        var token = TestContext.Current.CancellationToken;
        var machine = new Machine();
        await using var pair = await RecipePair.OpenAsync(new RecipePair.Setup { Executor = machine });

        using (var primary = new SecsMessage(15, 35, replyExpected: false) { Item = L(U1(1), A("E"), U1(0), L(A("R"))) })
        {
            await pair.HostLink.PostAsync(primary, token);
        }

        await RecipePair.WaitUntilAsync(() => !machine.Seen.IsEmpty, "the machine to be asked");
        await pair.Host.RequestLargeAsync("R", token);

        Assert.Equal([35, 51, 52], pair.Witness.Seen.Select(static one => (int)one.Function));
    }

    // ------------------------------------------------------------------ what cannot be read, answered

    public static TheoryData<string, SecsItem?> UnreadableAnswers => new()
    {
        { "namespace", null },
        { "namespace", U1(0) },
        { "namespace", L(A("0"), L()) },
        { "namespace", L(U1(0), A("")) },
        { "namespace", L(U1(0), L(A("x"))) },
        { "namespace", L(SecsItem.U1(0, 1), L()) },
        { "namespace", L(U1(0), L(), L()) },
        { "space", L(A("1"), Reply(0)) },
        { "space", L(U1(1), U1(0)) },
        { "status", L(A("8"), A("1"), Reply(0)) },
        { "status", L(SecsItem.U1(), A("1"), Reply(0)) },
        { "status", L(U1(8), U1(1), Reply(0)) },
        { "version", L(U1(1), A("1"), Reply(0)) },
        { "version", L(A("A"), U1(1), Reply(0)) },
        { "store", L(A("1"), Reply(0)) },
        { "retrieve", L(A("1"), Reply(0)) },
        { "retrieve", L(L(L(A("G"))), Reply(0)) },
        { "act", L(A("A"), U1(1), U1(6), Reply(0)) },
        { "act", L(A("A"), SecsItem.U1(), U1(5), Reply(0)) },
        { "act", L(A("A"), A("1"), U1(5), Reply(1)) },
        { "act", L(U1(1), U1(1), U1(5), Reply(0)) },
        { "describe", L(L(), Reply(0)) },
        { "describe", L(L(L(), L()), Reply(0)) },
        { "describe", L(L(L(), L()), Reply(1)) },
        { "describe", L(L(L(L(A("B"), A("T")))), Reply(0)) },
        { "describe", L(L(L(L(U1(1), A("T"), U1(1)))), Reply(0)) },
        { "describe", L(L(L(L(A("B"), A("T"), A("1")))), Reply(0)) },
        { "download", L(U1(1), L(), Reply(0)) },
        { "download", L(A("R"), A(""), Reply(0)) },
        { "verify", L(U1(6), U1(0), A("R"), L(), Reply(0)) },
        { "verify", L(SecsItem.U1(), U1(0), A("R"), L(), Reply(0)) },
        { "verify", L(U1(5), SecsItem.U1(), A("R"), L(), Reply(0)) },
        { "verify", L(U1(5), U1(0), A("S"), L(), Reply(0)) },
        { "verify", L(U1(5), U1(0), A("R"), A(""), Reply(0)) },
        { "upload", L(A("S"), L(), A("x"), Reply(0)) },
        { "upload", L(A(""), L(), A("x"), Reply(0)) },
        { "upload", L(A("S"), L(), A("x"), Reply(1)) },
        { "upload", L(A("R"), L(), U1(1), Reply(0)) },
        { "inquire", A("0") },
        { "offer", null },
        { "offer", SecsItem.B() },
        { "request", L(B(0)) },
        { "notify", A("0") },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(UnreadableAnswers))]
    public async Task An_answer_that_cannot_be_read_or_is_about_something_else_throws(string what, SecsItem? answer)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await RecipePair.OpenWithAnswerAsync(() => answer);
        var host = pair.Host;

        await Assert.ThrowsAsync<SecsException>(async () => await (what switch
        {
            "namespace" => host.RenameNamespaceAsync("N", "M", token).AsTask(),
            "space" => host.GetSpaceAsync("N", token).AsTask(),
            "status" => host.GetStatusAsync("R", token).AsTask(),
            "version" => host.GetVersionAsync("N", "C", "R", "A", token).AsTask(),
            "store" => host.StoreAsync("R", RecipeSectionCode.GenericAndBody, new RecipeContents { Generic = new RecipeSection { Name = "G" }, Body = RecipeBody.Empty }, token).AsTask(),
            "retrieve" => host.RetrieveAsync("R", RecipeSectionCode.Generic, token).AsTask(),
            "act" => host.ActAsync(new RecipeAction { Command = RecipeCommand.Delete, Namespace = "N", RecipeIds = ["R"] }, token).AsTask(),
            "describe" => host.DescribeAsync("N", ["R"], token).AsTask(),
            "download" => host.DownloadAsync(Make.Recipe("R"), true, token).AsTask(),
            "verify" => host.VerifyAsync(new RecipeVerifyRequest { OperationId = 5, RecipeIds = ["R"] }, token).AsTask(),
            "upload" => host.UploadAsync("R", token).AsTask(),
            "inquire" => host.InquireAsync("R", 1, token).AsTask(),
            "offer" => host.OfferLargeAsync("R", true, token).AsTask(),
            "request" => host.RequestLargeAsync("R", token).AsTask(),
            _ => (Task)host.NotifyAsync(new RecipeNotification { Specification = "R", Change = RecipeChange.None }, token).AsTask(),
        }));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_refusal_need_not_repeat_what_was_asked()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await RecipePair.OpenAsync(new RecipePair.Setup
        {
            Script = static (function, _) => function switch
            {
                9 => L(SecsItem.U1(), A(""), Reply(1)),
                15 => L(SecsItem.B(), Reply(1)),
                17 => L(L(), Reply(1)),
                21 => L(A(""), SecsItem.U4(), U1(5), Reply(1)),
                23 => L(L(), Reply(1)),
                29 => L(U1(5), SecsItem.U4(), A(""), L(), Reply(1)),
                _ => L(A(""), L(), SecsItem.B(), Reply(1)),
            },
        });
        var host = pair.Host;

        Assert.Null((await host.GetStatusAsync("R", token)).Status);
        Assert.Null((await host.StoreAsync("R", RecipeSectionCode.EveryAgent, new RecipeContents { AgentSpecific = [] }, token)).Sections);
        Assert.Null((await host.RetrieveAsync("R", RecipeSectionCode.All, token)).Contents);
        Assert.Equal(0u, (await host.ActAsync(new RecipeAction { Command = RecipeCommand.Delete, Namespace = "N", RecipeIds = ["R"] }, token)).LinkId);
        Assert.Empty((await host.DescribeAsync("N", ["R", "S"], token)).Recipes);
        Assert.Equal((0u, ""), (await host.VerifyAsync(new RecipeVerifyRequest { OperationId = 5, RecipeIds = ["R"] }, token)) is var it ? (it.LinkId, it.RecipeId) : default);
        Assert.Null((await host.UploadAsync("R", token)).Recipe);
    }

    [Fact(Timeout = 15_000)]
    public async Task Names_are_compared_without_the_blanks_at_their_end_and_errors_do_not_hide_a_recipe()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await RecipePair.OpenAsync(new RecipePair.Setup
        {
            Script = static (function, _) => function == 31
                ? L(A("R   "), L(), A("x"), Reply(2))
                : L(U1(5), U1(0), A("R   "), L(), Reply(0)),
        });

        var uploaded = await pair.Host.UploadAsync("R", token);

        Assert.Equal("x", uploaded.Recipe!.Body.GetText());
        Assert.Equal(RecipeAcknowledgement.PerformedWithErrors, uploaded.Reply.Acknowledgement);
        Assert.Equal("R   ", (await pair.Host.VerifyAsync(new RecipeVerifyRequest { OperationId = 5, RecipeIds = ["R"] }, token)).RecipeId);
    }

    // ------------------------------------------------------------------ parts and bodies

    [Theory(Timeout = 15_000)]
    [InlineData(RecipeSectionCode.Generic, "G(Author=me) - -", 1)]
    [InlineData(RecipeSectionCode.GenericAndBody, "G(Author=me) text 78 -", 2)]
    [InlineData(RecipeSectionCode.EveryAgent, "- - S()|S();", 3)]
    [InlineData(RecipeSectionCode.All, "G(Author=me) text 78 S()|S();", 3)]
    [InlineData(RecipeSectionCode.OneAgent, "- - S();", 3)]
    [InlineData(RecipeSectionCode.GenericBodyAndOneAgent, "G(Author=me) text 78 S();", 3)]
    public async Task Each_code_carries_its_own_parts(RecipeSectionCode sections, string expected, int parts)
    {
        var token = TestContext.Current.CancellationToken;
        var code = (int)sections;
        var contents = new RecipeContents
        {
            Generic = (code & 1) != 0 ? new RecipeSection { Name = "G", Attributes = [new RecipeAttribute("Author", "me")] } : null,
            Body = (code & 2) != 0 ? RecipeBody.FromText("x") : null,
            AgentSpecific = (code & 4) != 0 ? [new RecipeSection { Name = "S" }, new RecipeSection { Name = "S" }] : (code & 8) != 0 ? [new RecipeSection { Name = "S" }] : null,
        };
        var service = new Namespaces { Contents = contents };
        await using var pair = await RecipePair.OpenAsync(new RecipePair.Setup { Namespaces = service });

        Assert.True((await pair.Host.StoreAsync("R", sections, contents, token)).Reply.IsSuccessful);
        Assert.Equal($"store {sections} of R: {expected}", service.Seen.Last());
        Assert.Equal(expected, (await pair.Host.RetrieveAsync("R", sections, token)).Contents!.Print());

        using var raw = await pair.SendAsync(17, L(A("R"), B((byte)code)), token);
        Assert.Equal(parts, raw.Item![0].Count);
        Assert.Empty(pair.Witness.Mismatches);

        foreach (var other in Enum.GetValues<RecipeSectionCode>().Where(one => one != sections && !(one is RecipeSectionCode.EveryAgent or RecipeSectionCode.All && (code & 8) != 0 && ((int)one & 3) == (code & 3))))
        {
            await Assert.ThrowsAsync<ArgumentException>("contents", async () => await pair.Host.StoreAsync("R", other, contents, token));
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task An_empty_body_that_was_asked_for_is_a_body()
    {
        var token = TestContext.Current.CancellationToken;
        var service = new Namespaces { Contents = new RecipeContents { Generic = new RecipeSection { Name = "G" }, Body = RecipeBody.Empty } };
        await using var pair = await RecipePair.OpenAsync(new RecipePair.Setup { Namespaces = service });

        Assert.Equal(0, (await pair.Host.RetrieveAsync("R", RecipeSectionCode.GenericAndBody, token)).Contents!.Body!.Length);
        Assert.True((await pair.Host.StoreAsync("R", RecipeSectionCode.GenericAndBody, service.Contents, token)).Reply.IsSuccessful);
        Assert.Equal("store GenericAndBody of R: G() bytes  -", service.Seen.Last());

        // One with nothing in it that was not refused is a recipe with nothing in it.
        service.Contents = null;
        Assert.NotNull((await pair.Host.RetrieveAsync("R", RecipeSectionCode.Generic, token)).Contents);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(0)]
    [InlineData(65_536)]
    [InlineData(65_537)]
    [InlineData(400_000)]
    public async Task A_body_of_any_length_arrives_as_it_was(int length)
    {
        var token = TestContext.Current.CancellationToken;
        using var store = new RecipeStore();
        await using var pair = await RecipePair.OpenAsync(new RecipePair.Setup { Executor = store });
        var bytes = Make.Pattern(length);
        var text = string.Concat(bytes.Select(static one => (char)one));

        // Memory from the pool is as whoever had it left it, and must not be right by accident.
        List<byte[]> rented = [.. Enumerable.Range(0, 16).Select(_ => ArrayPool<byte>.Shared.Rent(length + 1024))];
        rented.ForEach(static one => Array.Fill(one, (byte)0xA5));
        rented.ForEach(static one => ArrayPool<byte>.Shared.Return(one));

        Assert.True((await pair.Host.DownloadAsync(new Recipe { Specification = "B", Body = RecipeBody.From(bytes) }, false, token)).Reply.IsSuccessful);
        Assert.True((await store.FindAsync("B", token))!.Body.Bytes().AsSpan().SequenceEqual(bytes));
        Assert.True((await pair.Host.DownloadAsync(new Recipe { Specification = "T", Body = RecipeBody.FromText(text) }, false, token)).Reply.IsSuccessful);

        // The memory the messages arrived in is given back and used again.
        await pair.Host.DownloadAsync(new Recipe { Specification = "C", Body = RecipeBody.From(new byte[length]) }, false, token);

        var binary = (await pair.Host.UploadAsync("B", token)).Recipe!.Body;
        var ascii = (await pair.Host.UploadAsync("T", token)).Recipe!.Body;

        Assert.False(binary.IsText);
        Assert.True(binary.Bytes().AsSpan().SequenceEqual(bytes));
        Assert.True(ascii.IsText);

        // Not Assert.Equal: a message with control characters in it is lost on the way to the test runner, and
        // the failure with it.
        Assert.True(ascii.GetText() == text, "The text is not what was sent.");
        Assert.Empty(pair.Witness.Mismatches);
    }

    [Fact(Timeout = 15_000)]
    public async Task Null_arguments_throw()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await RecipePair.OpenAsync();
        var host = pair.Host;

        await Null("recipe", async () => await host.InquireAsync(null!, 1, token));
        await Null("notification", async () => await host.NotifyAsync(null!, token));
        await Null("transaction", async () => await host.HandleAsync(null!, token));
        await Null("recipeNamespace", async () => await host.ChangeNamespaceAsync(null!, RecipeNamespaceCommand.Create, token));
        await Null("newName", async () => await host.RenameNamespaceAsync("", null!, token));
        await Null("objectSpecification", async () => await host.GetSpaceAsync(null!, token));
        await Null("recipe", async () => await host.GetStatusAsync(null!, token));
        await Null("recipeClass", async () => await host.GetVersionAsync("", null!, "", "", token));
        await Null("recipe", async () => await host.SaveAsync(null!, true, token));
        await Null("contents", async () => await host.StoreAsync("", RecipeSectionCode.Generic, null!, token));
        await Null("recipe", async () => await host.RetrieveAsync(null!, RecipeSectionCode.Generic, token));
        await Null("newId", async () => await host.RenameAsync("", null!, true, token));
        await Null("action", async () => await host.ActAsync(null!, token));
        await Null("recipeIds", async () => await host.DescribeAsync("", null!, token));
        await Null("parameters", async () => await host.UpdateParametersAsync("", "", null!, token));
        await Null("recipe", async () => await host.DownloadAsync(null!, true, token));
        await Null("request", async () => await host.VerifyAsync(null!, token));
        await Null("recipe", async () => await host.UploadAsync(null!, token));
        await Null("selections", async () => await host.SelectAsync("", null!, token));
        await Null("recipeIds", async () => await host.RemoveAsync("", RecipeRemoval.Delete, null!, token));
        await Null("name", async () => await host.OfferLargeAsync(null!, true, token));
        await Null("name", async () => await host.RequestLargeAsync(null!, token));
        await Null("result", async () => await host.SendVerificationAsync("", "", null!, token));

        Assert.Empty(pair.Witness.Seen);

        static Task Null(string name, Func<Task> ask) => Assert.ThrowsAsync<ArgumentNullException>(name, ask);
    }

    private static void AssertWitness(RecipePair pair, IEnumerable<int> functions)
    {
        Assert.Empty(pair.Witness.Mismatches);
        Assert.Empty(pair.Witness.NeverFilled);
        Assert.Empty(pair.Witness.EmptyInAnotherFormat);
        Assert.Equal(functions, pair.Witness.Seen.Select(static one => (int)one.Function).Distinct().Order());
    }

    private static SecsItem Reply(byte code) => L(U1(code), L());

    private static SecsItem L(params SecsItem[] items) => SecsItem.L(items);

    private static SecsItem A(string text) => SecsItem.A(text);

    private static SecsItem U1(byte value) => SecsItem.U1(value);

    private static SecsItem B(byte value) => SecsItem.B(value);

    private static SecsItem Yes() => SecsItem.Boolean(true);
}
