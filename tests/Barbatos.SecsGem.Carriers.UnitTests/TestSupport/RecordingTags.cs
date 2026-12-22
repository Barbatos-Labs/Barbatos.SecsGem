// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Carriers.UnitTests;

/// <summary>A tag reader that keeps what it was asked and one tag's worth of data.</summary>
internal sealed class RecordingTags : ICarrierTagAccess
{
    public List<CarrierTagRequest> Asked { get; } = [];

    public string Data { get; set; } = "DATA";

    public CarrierActionResult Answer { get; set; } = new() { Acknowledgement = CarrierAcknowledgement.Performed };

    public ValueTask<CarrierTagReadResult> ReadAsync(CarrierTagRequest request, CancellationToken cancellationToken)
    {
        Asked.Add(request);

        return ValueTask.FromResult(new CarrierTagReadResult { Result = Answer, Data = Data });
    }

    public ValueTask<CarrierActionResult> WriteAsync(
        CarrierTagRequest request,
        string data,
        CancellationToken cancellationToken)
    {
        Asked.Add(request);
        Data = data;

        return ValueTask.FromResult(Answer);
    }
}
