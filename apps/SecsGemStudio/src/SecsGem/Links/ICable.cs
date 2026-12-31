// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGemStudio.Domain;

namespace Barbatos.SecsGemStudio.SecsGem.Links;

/// <summary>What a host and a machine reach each other over, with what a scenario can do to it.</summary>
/// <remarks>Both ends run from the beginning, as they do in a factory, and nothing comes of it until it is plugged in.</remarks>
internal interface ICable : IAsyncDisposable
{
    /// <summary>Gets what is to go wrong on it.</summary>
    Faults Faults { get; }

    /// <summary>Gets what kept an end from connecting the last time it tried, if something is known.</summary>
    string? Trouble { get; }

    /// <summary>Makes one end of it, for the library.</summary>
    ISecsTransport End(EndpointRole side, SecsGemOptions options);

    /// <summary>Lets the two ends meet, or meet again.</summary>
    void Plug();

    /// <summary>Ends the connection, and keeps the two apart until the cable is plugged in again.</summary>
    /// <param name="by">Who ends it. What that side has sent still arrives, and what is on its way to it does not.</param>
    /// <param name="separate">Whether it says so first.</param>
    void Unplug(EndpointRole by, bool separate);

    /// <summary>Has something happen to the cable, and keeps the two apart until it is plugged in again.</summary>
    /// <param name="isNoticed">
    /// Whether both ends know at once. If they do not, what they send is on its way until the cable is back, and
    /// each of them believes in the connection for as long as its timers do.
    /// </param>
    void Pull(bool isNoticed);
}
