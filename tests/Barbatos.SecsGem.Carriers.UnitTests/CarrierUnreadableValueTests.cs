// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Carriers.UnitTests;

/// <summary>An attribute value this end cannot read is refused, and changes nothing.</summary>
/// <remarks>
/// A carrier's two settable attributes are labels a host may set to the empty string, so reading a
/// number as empty cleared the lot and answered <c>Successful</c>.
/// </remarks>
public class CarrierUnreadableValueTests
{
    private static async Task<(Carrier Carrier, CarrierObjectProvider Provider)> LoadedAsync(CancellationToken token)
    {
        var manager = new CarrierManager();

        manager.AddPort(1);
        manager.SetServiceStatus(1, inService: true);
        manager.SetTransferState(1, PortTransferState.ReadyToLoad);
        manager.PlaceCarrier(1, "CAR-001");

        var provider = new CarrierObjectProvider(manager);

        Assert.Equal(
            ObjectAcknowledgement.Successful,
            await SetAsync(
                provider,
                "CAR-001",
                token,
                ("LotID", SecsItem.A("LOT-7")),
                ("Usage", SecsItem.A("Product"))));

        return (manager.FindCarrier("CAR-001")!, provider);
    }

    private static async Task<ObjectAcknowledgement> SetAsync(
        CarrierObjectProvider provider,
        string specification,
        CancellationToken token,
        params (string Name, SecsItem Value)[] attributes)
        => Assert.Single(await provider.SetAttributesAsync(
            new ObjectAttributeWrite
            {
                Objects = [specification],
                Attributes = [.. attributes.Select(pair => new ObjectAttribute { Name = pair.Name, Value = pair.Value })],
            },
            token)).Acknowledgement;

    /// <summary>Items that are there and are not text.</summary>
    private static SecsItem Shape(string shape) => shape switch
    {
        "a number" => SecsItem.U4(7),
        "a list" => SecsItem.L(SecsItem.A("LOT-9")),
        "a float" => SecsItem.F4(1.5f),
        "bytes" => SecsItem.B(1, 2),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    [Theory(Timeout = 15_000)]
    [InlineData("a number")]
    [InlineData("a list")]
    [InlineData("a float")]
    [InlineData("bytes")]
    public async Task A_label_that_is_not_text_is_refused_and_leaves_both_labels_alone(string shape)
    {
        var token = TestContext.Current.CancellationToken;
        var (carrier, provider) = await LoadedAsync(token);

        Assert.Equal(ObjectAcknowledgement.Error, await SetAsync(provider, "CAR-001", token, ("LotID", Shape(shape))));
        Assert.Equal(ObjectAcknowledgement.Error, await SetAsync(provider, "CAR-001", token, ("Usage", Shape(shape))));

        // The one before it is not written either.
        Assert.Equal(
            ObjectAcknowledgement.Error,
            await SetAsync(provider, "CAR-001", token, ("LotID", SecsItem.A("LOT-9")), ("Usage", Shape(shape))));

        Assert.Equal(("LOT-7", "Product"), (carrier.LotId, carrier.Usage));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_empty_label_is_still_a_value_and_one_not_named_is_left_alone()
    {
        var token = TestContext.Current.CancellationToken;
        var (carrier, provider) = await LoadedAsync(token);

        Assert.Equal(
            ObjectAcknowledgement.Successful,
            await SetAsync(provider, "CAR-001", token, ("LotID", SecsItem.A(string.Empty))));

        Assert.Equal((string.Empty, "Product"), (carrier.LotId, carrier.Usage));

        Assert.Equal(ObjectAcknowledgement.Successful, await SetAsync(provider, "CAR-001", token, ("Usage", SecsItem.L())));
        Assert.Equal(string.Empty, carrier.Usage);
    }
}
