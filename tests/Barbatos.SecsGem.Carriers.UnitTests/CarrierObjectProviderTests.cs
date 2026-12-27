// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Testing;
using static Barbatos.SecsGem.Carriers.UnitTests.Machine;

namespace Barbatos.SecsGem.Carriers.UnitTests;

/// <summary>Carriers, ports and shelves as objects a host can read over stream 14.</summary>
public sealed class CarrierObjectProviderTests
{
    private static readonly string[] CarrierNames =
    [
        "Capacity", "SubstrateCount", "ContentMap", "SlotMap", "Usage", "CarrierIDStatus",
        "CarrierAccessingStatus", "SlotMapStatus", "LocationID", "Reason",
    ];

    private static readonly string[] PortNames =
    [
        "PTN", "LocationID", "CarrierID", "PortTransferState", "AccessMode",
        "PortAssociationState", "LoadPortReservationState", "CarrierIDReaderStatus",
    ];

    private static CarrierManager Occupied()
    {
        var manager = WithPorts(1, 2);

        manager.AddStorageLocation("BUFFER-1");
        Accepted(manager.Do(CarrierActions.CarrierNotification, properties: FourSlots()));
        manager.Land();
        Accepted(manager.ReadSlotMap(Name, Slots(1, 1, 1, 1)));

        return manager;
    }

    private static async Task<Dictionary<string, SecsItem>> ReadAsync(CarrierManager manager, string type, string id, params string[] names)
        => (await new CarrierObjectProvider(manager).LookAsync(type, id, names))!;

    [Fact]
    public async Task A_carrier_is_read_with_everything_known_about_it()
    {
        var read = await ReadAsync(Occupied(), "Carrier", Name);

        Assert.Equal(CarrierNames, read.Keys);
        Assert.Equal((byte)4, read["Capacity"].FirstValueOrDefault<byte>());
        Assert.Equal((byte)4, read["SubstrateCount"].FirstValueOrDefault<byte>());
        Assert.Equal("PRODUCT", read["Usage"].GetString());
        Assert.Equal("LP1", read["LocationID"].GetString());
        Assert.Equal((byte)CarrierIdStatus.IdVerificationOk, read["CarrierIDStatus"].FirstValueOrDefault<byte>());
        Assert.Equal((byte)CarrierSlotMapStatus.WaitingForHost, read["SlotMapStatus"].FirstValueOrDefault<byte>());
        Assert.Equal((byte)CarrierAccessStatus.NotAccessed, read["CarrierAccessingStatus"].FirstValueOrDefault<byte>());

        // Why the map waits, which is a number a host has to be told apart from nought.
        Assert.Equal((byte)CarrierReason.VerificationByEquipmentUnsuccessful, read["Reason"].FirstValueOrDefault<byte>());

        // One item a slot and one pair a slot, in the order of the slots.
        Assert.Equal([3, 3, 3, 3], read["SlotMap"].Items.ToArray().Select(one => (int)one.FirstValueOrDefault<byte>()));
        Assert.Equal(["W1", "W2", "", "W4"], read["ContentMap"].Items.ToArray().Select(one => one.Items[1].GetString()));
        Assert.Equal(["LOT-1", "LOT-1", "", "LOT-2"], read["ContentMap"].Items.ToArray().Select(one => one.Items[0].GetString()));
    }

    [Fact]
    public async Task A_carrier_that_never_waited_has_no_reason_and_not_the_first_one()
    {
        var manager = WithPorts(1);
        manager.Land();

        var read = await ReadAsync(manager, CarrierObjectProvider.CarrierType, Name, "Reason");

        Assert.Equal(0, read["Reason"].Count);
        Assert.False(read["Reason"].IsList);
    }

    [Fact]
    public async Task A_port_and_a_shelf_are_read_under_names_of_their_own()
    {
        var manager = Occupied();
        Accepted(manager.DoAtPort(PortActions.ReserveAtPort, 2));
        Accepted(manager.SetIdReaderAvailable(2, isAvailable: false));

        var first = await ReadAsync(manager, "LoadPort", "1");
        var second = await ReadAsync(manager, CarrierObjectProvider.LoadPortType, CarrierObjectProvider.PortObjectId(2));
        var shelf = await ReadAsync(manager, "StorageLocation", "BUFFER-1");

        Assert.Equal(PortNames, first.Keys);
        Assert.Equal((byte)1, first["PTN"].FirstValueOrDefault<byte>());
        Assert.Equal("LP1", first["LocationID"].GetString());
        Assert.Equal(Name, first["CarrierID"].GetString());
        Assert.Equal((byte)PortTransferState.TransferBlocked, first["PortTransferState"].FirstValueOrDefault<byte>());
        Assert.Equal((byte)PortAssociationState.Associated, first["PortAssociationState"].FirstValueOrDefault<byte>());
        Assert.Equal((byte)PortAccessMode.Manual, first["AccessMode"].FirstValueOrDefault<byte>());
        Assert.Equal((byte)PortReservationState.Reserved, second["LoadPortReservationState"].FirstValueOrDefault<byte>());
        Assert.Equal(string.Empty, second["CarrierID"].GetString());
        Assert.Equal((byte)1, first["CarrierIDReaderStatus"].FirstValueOrDefault<byte>());
        Assert.Equal((byte)0, second["CarrierIDReaderStatus"].FirstValueOrDefault<byte>());

        Assert.Equal(["CarrierID"], shelf.Keys);
        Assert.Equal(string.Empty, shelf["CarrierID"].GetString());

        Accepted(manager.StoreCarrier("BUFFER-1", Name));
        Assert.Equal(Name, (await ReadAsync(manager, "StorageLocation", "BUFFER-1"))["CarrierID"].GetString());
    }

    [Fact]
    public async Task The_types_are_the_ones_the_machine_has()
    {
        var token = TestContext.Current.CancellationToken;
        var provider = new CarrierObjectProvider(Occupied());

        Assert.Equal(["Carrier", "LoadPort", "StorageLocation"], await provider.GetObjectTypesAsync(token));
        Assert.Equal(["Carrier", "LoadPort"], await new CarrierObjectProvider(WithPorts(1)).GetObjectTypesAsync(token));
        Assert.Equal([Name], await provider.GetInstancesAsync("Carrier", token));
        Assert.Equal(["1", "2"], await provider.GetInstancesAsync("LoadPort", token));
        Assert.Equal(["BUFFER-1"], await provider.GetInstancesAsync("StorageLocation", token));
        Assert.Empty(await provider.GetInstancesAsync("Substrate", token));
        Assert.Equal(CarrierNames, await provider.GetAttributeNamesAsync("Carrier", token));
        Assert.Equal(PortNames, await provider.GetAttributeNamesAsync("LoadPort", token));
        Assert.Equal(["CarrierID"], await provider.GetAttributeNamesAsync("StorageLocation", token));
        Assert.Empty(await provider.GetAttributeNamesAsync("Substrate", token));
    }

    [Fact]
    public async Task An_object_or_an_attribute_there_is_none_of_is_left_out()
    {
        var manager = Occupied();
        var provider = new CarrierObjectProvider(manager);

        foreach (var (type, name) in new[]
        {
            ("Carrier", "CAR-404"), ("LoadPort", Name), ("Carrier", "1"), ("LoadPort", "9"),
            ("StorageLocation", "BUFFER-9"), ("Substrate", Name),
        })
        {
            Assert.Null(await provider.LookAsync(type, name));
        }

        Assert.Equal(["Usage"], (await ReadAsync(manager, "Carrier", Name, "Usage", "Colour")).Keys);
    }

    [Fact]
    public async Task Nothing_here_is_a_hosts_to_set_over_stream_14()
    {
        var manager = Occupied();
        var before = manager.Picture();

        var provider = new CarrierObjectProvider(manager);

        foreach (var type in await provider.GetObjectTypesAsync(TestContext.Current.CancellationToken))
        {
            foreach (var name in await provider.GetAttributeNamesAsync(type, TestContext.Current.CancellationToken))
            {
                Assert.Equal(
                    [ServiceErrorCodes.ReadOnlyAttribute],
                    await provider.TellAsync(type, type switch { "Carrier" => Name, "LoadPort" => "1", _ => "BUFFER-1" }, (name, SecsItem.A("TEST"))));
            }
        }

        Assert.Equal([ServiceErrorCodes.UnknownAttributeName], await provider.TellAsync("Carrier", Name, ("Colour", SecsItem.A("red"))));
        Assert.Equal([ServiceErrorCodes.UnsupportedOption], (await ((IObjectProvider)provider).MakeAsync("LoadPort")).Errors.Codes());
        Assert.Equal(before, manager.Picture());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_reads_the_slot_map_over_the_link()
    {
        await using var pair = CarrierPair.Start();
        await pair.OpenAsync();

        Accepted(pair.Manager.SetTransferState(1, PortTransferState.ReadyToLoad));
        pair.Manager.Verify();

        var slots = 0;

        Assert.True((await pair.HostObjects.GetAttributesAsync(
            "Carrier",
            Name,
            ["SlotMap"],
            read => slots = Assert.Single(read.Attributes).Value.Count,
            TestContext.Current.CancellationToken)).IsSuccessful);
        Assert.Equal(4, slots);
    }
}
