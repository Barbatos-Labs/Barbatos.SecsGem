// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>The provider that keeps objects in memory, and several providers behind one.</summary>
public class ObjectProviderTests
{
    private static readonly ObjectName Chamber = new("Chamber", "PM1");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static ObjectAttribute Text(string name, string value) => new() { Name = name, Value = SecsItem.A(value) };

    /// <summary>What a provider has to do and nothing else.</summary>
    private sealed class Plain(string type, params string[] ids) : IObjectProvider
    {
        public ValueTask<IReadOnlyList<string>> GetObjectTypesAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>([type]);

        public ValueTask<IReadOnlyList<string>> GetAttributeNamesAsync(string objectType, CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>(["State", type]);

        public ValueTask<IReadOnlyList<string>> GetInstancesAsync(string objectType, CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>(ids);

        public ValueTask<IReadOnlyList<ObjectAttribute>?> ReadAsync(
            ObjectName name,
            IReadOnlyList<string> attributes,
            CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<ObjectAttribute>?>(
                name.ObjectType == type && ids.Contains(name.ObjectId) ? [.. attributes.Select(one => Text(one, type))] : null);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_value_is_copied_in_and_read_out_fresh()
    {
        var token = TestContext.Current.CancellationToken;
        var objects = new ObjectInMemoryProvider { AllowNewAttributes = true };
        objects.Add(Chamber);

        // Two that the codec decoded and that rent from the pool, which is churned once they are gone.
        foreach (var (name, fill) in new[] { ("Map", (byte)1), ("Trace", (byte)2) })
        {
            using var arrived = SecsItem.Decode(SecsItem.B(Enumerable.Repeat(fill, 4_000).ToArray()).ToByteArray());

            Assert.True(name != "Map" || objects.Set(Chamber, name, arrived));
            Assert.Empty(name == "Map" ? [] : await objects.WriteAsync(Chamber, [new ObjectAttribute { Name = name, Value = arrived }], token));
        }

        for (var round = 0; round < 3; round++)
        {
            using var churn = SecsItem.Decode(SecsItem.B(Enumerable.Repeat((byte)9, 4_000).ToArray()).ToByteArray());

            var read = await objects.ReadAsync(Chamber, ["Map", "Trace"], token);

            Assert.All(read![0].Value.GetSpan<byte>().ToArray(), static value => Assert.Equal(1, value));
            Assert.All(read[1].Value.GetSpan<byte>().ToArray(), static value => Assert.Equal(2, value));

            foreach (var one in read)
            {
                one.Value.Dispose();
            }
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_misspelt_attribute_is_only_added_when_that_is_allowed()
    {
        var token = TestContext.Current.CancellationToken;
        var objects = new ObjectInMemoryProvider();
        objects.Add(Chamber);
        Assert.True(objects.Set(Chamber, "Recipe", SecsItem.A("ETCH")));
        Assert.False(objects.Set(new ObjectName("Chamber", "PM2"), "Recipe", SecsItem.A("ETCH")));

        Assert.Equal(
            ServiceErrorCodes.UnknownAttributeName,
            Assert.Single(await objects.WriteAsync(Chamber, [Text("Recipe", "CLEAN"), Text("Recpie", "CLEAN")], token)).Code);
        Assert.Equal("ETCH", Assert.Single((await objects.ReadAsync(Chamber, ["Recipe", "Recpie"], token))!).Value.GetString());

        objects.AllowNewAttributes = true;
        Assert.Empty(await objects.WriteAsync(Chamber, [Text("Recpie", "CLEAN")], token));
        Assert.Equal(["Recipe", "Recpie"], await objects.GetAttributeNamesAsync("Chamber", token));

        Assert.Equal(ServiceErrorCodes.UnknownObjectInstance, Assert.Single(await objects.WriteAsync(new ObjectName("Chamber", "PM2"), [], token)).Code);
        Assert.Equal(ServiceErrorCodes.UnknownObjectInstance, Assert.Single(await objects.DeleteAsync(new ObjectName("Chamber", "PM2"), [], token)).Code);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_type_is_still_there_when_its_last_object_is_gone()
    {
        var token = TestContext.Current.CancellationToken;
        var objects = new ObjectInMemoryProvider();
        objects.Add(Chamber);

        Assert.Empty(await objects.DeleteAsync(Chamber, [], token));
        Assert.Equal(0, objects.Count);
        Assert.Equal(["Chamber"], await objects.GetObjectTypesAsync(token));

        objects.Clear();
        Assert.Empty(await objects.GetObjectTypesAsync(token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_number_the_machine_gives_is_one_nobody_has()
    {
        var token = TestContext.Current.CancellationToken;
        var objects = new ObjectInMemoryProvider();
        objects.Add(new ObjectName("Lot", "Lot1"));

        Assert.Equal("Lot2", (await objects.CreateAsync(new ObjectCreateRequest { ObjectType = "Lot" }, token)).ObjectId);
        Assert.Equal("Lot3", (await objects.CreateAsync(new ObjectCreateRequest { ObjectType = "Lot" }, token)).ObjectId);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_a_provider_does_not_do_it_refuses()
    {
        var token = TestContext.Current.CancellationToken;
        IObjectProvider plain = new Plain("Chamber", "PM1");

        Assert.Equal(
            [ServiceErrorCodes.ReadOnlyAttribute, ServiceErrorCodes.UnknownAttributeName],
            (await plain.WriteAsync(Chamber, [Text("State", "x"), Text("Colour", "x")], token)).Select(static one => one.Code!.Value));
        Assert.Null(await plain.FindOwnerAsync([Chamber], token));
        Assert.Equal(ServiceErrorCodes.UnsupportedOption, Assert.Single((await plain.CreateAsync(new ObjectCreateRequest { ObjectType = "Chamber" }, token)).Errors).Code);
        Assert.Equal(ServiceErrorCodes.UnsupportedOption, Assert.Single(await plain.DeleteAsync(Chamber, [], token)).Code);
        Assert.Equal(ServiceErrorCodes.UnsupportedOption, Assert.Single((await plain.AttachAsync(new ObjectAttachRequest { Target = Chamber }, token)).Errors).Code);
        Assert.Equal(
            ServiceErrorCodes.UnsupportedOption,
            Assert.Single((await plain.ActOnAttachedAsync(new ObjectAttachedActionRequest { Target = Chamber, Command = ObjectCommand.Attach, Token = 1 }, token)).Errors).Code);
        Assert.Equal(
            ServiceErrorCodes.UnsupportedOption,
            Assert.Single((await plain.ActOnSupervisedAsync(new ObjectSupervisedActionRequest { Supervisor = Chamber, Command = ObjectCommand.Attach, TargetSpecification = "PM2" }, token)).Errors).Code);
        Assert.Empty(await plain.GetServiceNamesAsync("Chamber", token));
        Assert.Empty(await plain.GetServiceParameterNamesAsync("Chamber", "PURGE", token));
        Assert.Equal(ObjectServiceAcknowledgement.UnknownService, (await plain.RequestServiceAsync(new ObjectServiceRequest { Service = "PURGE" }, token)).Acknowledgement);
    }

    [Fact(Timeout = 15_000)]
    public async Task Several_providers_are_one_and_each_question_reaches_the_one_that_knows()
    {
        var token = TestContext.Current.CancellationToken;
        var workshop = new Workshop();
        IObjectProvider all = new CompositeObjectProvider(new Plain("Lot", "LOT-7"), new Plain("Chamber", "PMX"), workshop);

        Assert.Equal(["Lot", "Chamber", "Robot"], await all.GetObjectTypesAsync(token));

        // Two have chambers: their objects are together, and one is asked of the provider that has it.
        Assert.Equal(["PMX", "PM1", "PM2", "PM3"], await all.GetInstancesAsync("Chamber", token));
        Assert.Equal(["State", "Chamber", "Capacity", "Recipe"], await all.GetAttributeNamesAsync("Chamber", token));
        Assert.Empty(await all.GetInstancesAsync("Gripper", token));
        Assert.Empty(await all.GetAttributeNamesAsync("Gripper", token));

        Assert.Equal("ETCH", Assert.Single((await all.ReadAsync(Chamber, ["Recipe"], token))!).Value.GetString());
        Assert.Equal("Chamber", Assert.Single((await all.ReadAsync(new ObjectName("Chamber", "PMX"), ["State"], token))!).Value.GetString());
        Assert.Null(await all.ReadAsync(new ObjectName("Lot", "PM1"), [], token));

        Assert.Empty(await all.WriteAsync(Chamber, [Text("Recipe", "CLEAN")], token));
        Assert.Equal(ServiceErrorCodes.ReadOnlyAttribute, Assert.Single(await all.WriteAsync(new ObjectName("Chamber", "PMX"), [Text("State", "x")], token)).Code);
        Assert.Equal(ServiceErrorCodes.UnknownObjectInstance, Assert.Single(await all.WriteAsync(new ObjectName("Chamber", "PM9"), [], token)).Code);
        Assert.Same(workshop.Inside, await all.FindOwnerAsync([Chamber], token));
        Assert.Null(await all.FindOwnerAsync([new ObjectName("Lot", "LOT-7")], token));

        Assert.Equal(Workshop.Token, (await all.AttachAsync(new ObjectAttachRequest { Target = Chamber }, token)).Token);
        Assert.Empty((await all.ActOnAttachedAsync(new ObjectAttachedActionRequest { Target = Chamber, Command = ObjectCommand.Detach, Token = Workshop.Token }, token)).Errors);
        Assert.Empty((await all.ActOnSupervisedAsync(new ObjectSupervisedActionRequest { Supervisor = Chamber, Command = ObjectCommand.Attach, TargetSpecification = "PM2" }, token)).Errors);
        Assert.Equal(["PURGE", "VENT"], await all.GetServiceNamesAsync("Chamber", token));
        Assert.Equal(["GAS", "SECONDS"], await all.GetServiceParameterNamesAsync("Chamber", "PURGE", token));
        Assert.Empty(await all.DeleteAsync(Chamber, [], token));
        Assert.Equal(["PM2", "PM3"], await workshop.GetInstancesAsync("Chamber", token));

        ObjectName gone = Chamber;
        Assert.Equal(ServiceErrorCodes.UnknownObjectInstance, Assert.Single(await all.DeleteAsync(gone, [], token)).Code);
        Assert.Equal(ServiceErrorCodes.UnknownObjectInstance, Assert.Single((await all.AttachAsync(new ObjectAttachRequest { Target = gone }, token)).Errors).Code);
        Assert.Equal(
            ServiceErrorCodes.UnknownObjectInstance,
            Assert.Single((await all.ActOnAttachedAsync(new ObjectAttachedActionRequest { Target = gone, Command = ObjectCommand.Attach, Token = 1 }, token)).Errors).Code);
        Assert.Equal(
            ServiceErrorCodes.UnknownObjectInstance,
            Assert.Single((await all.ActOnSupervisedAsync(new ObjectSupervisedActionRequest { Supervisor = gone, Command = ObjectCommand.Attach, TargetSpecification = "PM2" }, token)).Errors).Code);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_create_goes_on_to_the_provider_that_makes_that_type()
    {
        var token = TestContext.Current.CancellationToken;
        var workshop = new Workshop();
        IObjectProvider all = new CompositeObjectProvider(new Plain("Chamber"), workshop, new ObjectInMemoryProvider());

        Assert.Equal("PM4", (await all.CreateAsync(new ObjectCreateRequest { ObjectType = "Chamber", ObjectId = "PM4" }, token)).ObjectId);

        // A refusal that is about the request ends it. The next provider would only refuse it differently.
        Assert.Equal(
            ServiceErrorCodes.ObjectIdentifierInUse,
            Assert.Single((await all.CreateAsync(new ObjectCreateRequest { ObjectType = "Chamber", ObjectId = "PM1" }, token)).Errors).Code);
        Assert.Equal(
            ServiceErrorCodes.UnknownObjectType,
            Assert.Single((await all.CreateAsync(new ObjectCreateRequest { ObjectType = "Gripper" }, token)).Errors).Code);
        Assert.Equal(
            ServiceErrorCodes.UnsupportedOption,
            Assert.Single((await ((IObjectProvider)new CompositeObjectProvider(new Plain("Chamber"))).CreateAsync(new ObjectCreateRequest { ObjectType = "Chamber" }, token)).Errors).Code);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_service_about_what_is_not_there_goes_to_the_one_that_makes_it()
    {
        var token = TestContext.Current.CancellationToken;
        var workshop = new Workshop { PurgeMakesChambers = true };
        IObjectProvider all = new CompositeObjectProvider(new Plain("Chamber", "PMX"), workshop);

        async Task<ObjectServiceAcknowledgement> AskAsync(string name)
            => (await all.RequestServiceAsync(new ObjectServiceRequest { Service = "PURGE", Target = new ObjectName("Chamber", name) }, token)).Acknowledgement;

        Assert.True(await all.CreatesWithServiceAsync("Chamber", "PURGE", token));
        Assert.False(await all.CreatesWithServiceAsync("Chamber", "VENT", token));
        Assert.False(await all.CreatesWithServiceAsync("Lot", "PURGE", token));
        Assert.Equal(ObjectServiceAcknowledgement.CompletionLater, await AskAsync("PM9"));

        // One that is there is asked where it is, and that provider knows no such service.
        Assert.Equal(ObjectServiceAcknowledgement.UnknownService, await AskAsync("PMX"));
        Assert.Single(workshop.Reached);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_service_goes_to_the_object_it_is_about_or_to_the_first_that_knows_it()
    {
        var token = TestContext.Current.CancellationToken;
        var workshop = new Workshop();
        IObjectProvider all = new CompositeObjectProvider(new Plain("Lot", "LOT-7"), workshop);

        Assert.Equal(
            ObjectServiceAcknowledgement.CompletionLater,
            (await all.RequestServiceAsync(new ObjectServiceRequest { Service = "PURGE" }, token)).Acknowledgement);
        Assert.Equal(
            ObjectServiceAcknowledgement.UnknownService,
            (await all.RequestServiceAsync(new ObjectServiceRequest { Service = "PURGE", Target = new ObjectName("Lot", "LOT-7") }, token)).Acknowledgement);
        Assert.Equal(
            ObjectServiceAcknowledgement.NoSuchObject,
            (await all.RequestServiceAsync(new ObjectServiceRequest { Service = "PURGE", Target = new ObjectName("Lot", "PM1") }, token)).Acknowledgement);
        Assert.Equal(
            ObjectServiceAcknowledgement.UnknownService,
            (await all.RequestServiceAsync(new ObjectServiceRequest { Service = "POLISH" }, token)).Acknowledgement);
        Assert.Equal(2, workshop.Reached.Count);
    }

    /// <summary>An interface's default does not fail to compile where a composite forgets to pass a call on.</summary>
    [Fact]
    public void The_composite_answers_every_member_itself()
    {
        var map = typeof(CompositeObjectProvider).GetInterfaceMap(typeof(IObjectProvider));

        Assert.All(map.TargetMethods, static method => Assert.Equal(typeof(CompositeObjectProvider), method.DeclaringType));
    }

    [Fact]
    public void A_composite_of_nothing_is_a_mistake()
    {
        Assert.Throws<ArgumentException>(static () => new CompositeObjectProvider());
        Assert.Throws<ArgumentException>(static () => new CompositeObjectProvider(new ObjectInMemoryProvider(), null!));
        Assert.Throws<ArgumentNullException>(static () => new CompositeObjectProvider(null!));
    }
}
