// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.SecsGem.Nodes;
using Barbatos.SecsGemStudio.Simulation;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGemStudio.SecsGem;

/// <summary>The nodes that are about a link, a host, a machine or a message.</summary>
internal sealed class SecsGemKit(ILoggerFactory? loggers = null) : INodeKit
{
    public IEnumerable<Issue> WhyNot(RunRequest request)
    {
        foreach (var link in LinksOf(request.Project, request.Scenario))
        {
            var where = new IssueLocation { Link = link.Id };

            if (link.Transport is TcpTransport && request.Speed != 1)
            {
                yield return IssueKinds.SpeedWithTcp.At(where, ("speed", request.Speed.Invariant()));
            }

            // Until there is a way to allow it, nothing leaves this program.
            if (link.Transport is TcpTransport || IsOutside(link.Host) || IsOutside(link.Equipment))
            {
                yield return IssueKinds.OutsideNotAllowed.At(where);
            }
        }

        bool IsOutside(LinkEnd end) => request.Project.FindEndpoint(end.Endpoint) is { Drive: EndpointDrive.External };
    }

    public INodeSet Open(RunSetup setup) => new SecsGemNodes(setup, loggers);

    /// <summary>Finds the links that a scenario and those inside it are about.</summary>
    private static IEnumerable<Link> LinksOf(SimulationProject project, Id<Scenario> scenario)
    {
        var machines = project.ScenariosFrom(scenario).SelectMany(found => found.Nodes).Select(node => node.Endpoint).ToHashSet();
        return project.Links.Where(link => machines.Contains(link.Equipment.Endpoint));
    }
}
