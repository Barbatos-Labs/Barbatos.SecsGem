// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;

namespace Barbatos.SecsGemStudio.Running;

/// <summary>Which real machines and which real MES a scenario may reach.</summary>
/// <remarks>
/// A command that goes to a machine by mistake is an accident in a factory. So there are none when Studio starts, they
/// are written down nowhere, and only a person puts them here, in the window. No tool of an agent knows of it. And it
/// is places, and not a yes: whoever said yes to one did not say it to the one that another customer has.
/// </remarks>
public interface IOutsideAccess
{
    /// <summary>Comes when <see cref="Allowed"/> is another, on the thread of whoever changed it.</summary>
    event EventHandler? Changed;

    /// <summary>Gets or sets the places. A run that is at one that is taken away is stopped. With another project there are none again.</summary>
    ValueList<TcpTransport> Allowed { get; set; }
}

/// <summary>What follows from the places that somebody allowed.</summary>
public static class OutsideAccessExtensions
{
    /// <summary>Asks whether a scenario may run, or the line for nothing, as far as this goes.</summary>
    /// <returns>Whether each of its links that leads outside goes to a place that somebody allowed.</returns>
    public static bool Allows(this IOutsideAccess access, SimulationProject project, Id<Domain.Graph.Scenario>? scenario)
        => access.Allows(project.LinksFrom(scenario));

    /// <summary>Asks whether links may be used.</summary>
    public static bool Allows(this IOutsideAccess access, IEnumerable<Link> links)
    {
        var allowed = access.Allowed;
        return links.All(link => link.Transport is not TcpTransport place || allowed.Contains(place));
    }
}
