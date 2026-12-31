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
        foreach (var link in request.Project.LinksFrom(request.Scenario).Where(link => link.IsOutside))
        {
            var where = new IssueLocation { Link = link.Id };

            if (request.Speed != 1)
            {
                yield return IssueKinds.SpeedWithTcp.At(where, ("speed", request.Speed.Invariant()));
            }

            if (!request.MayLeaveStudio)
            {
                yield return IssueKinds.OutsideNotAllowed.At(where);
            }
        }
    }

    public INodeSet Open(RunSetup setup) => new SecsGemNodes(setup, loggers);
}
