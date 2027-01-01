// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Floor;
using Barbatos.SecsGemStudio.Presentation.Machines;
using Barbatos.SecsGemStudio.Presentation.Messages;
using Barbatos.SecsGemStudio.Presentation.Production;

namespace Barbatos.SecsGemStudio.Presentation.Finding;

/// <summary>Finds all that the project has: scenarios with their steps, machines with their events, and what is kept.</summary>
public sealed class ProjectFinds(
    ProjectDesk desk,
    DrawingFinds drawing,
    ISelection selection,
    StudioPages pages,
    FloorViewModel floor,
    MachineViewModel machine,
    MessagesViewModel messages,
    ProductionViewModel production,
    LotsViewModel lots,
    IStudioTexts texts) : IFindSource
{
    /// <inheritdoc/>
    public IEnumerable<Found> All() => desk.Project is not { } project ? [] :
    [
        .. project.Scenarios.Select(OfScenario),
        .. project.Endpoints.Select(OfEndpoint),
        .. project.Links.Select(link => OfLink(link, project)),
        .. project.Products.Select(OfProduct),
        .. project.Scenarios.SelectMany(scenario => drawing.In(scenario, project)),
        .. project.Endpoints.Where(endpoint => endpoint.Role == EndpointRole.Equipment).SelectMany(OfDefinition),
        .. project.Messages.Select(OfKept),
        .. desk.State?.OfAll.Project.Customers.Select(OfCustomer) ?? [],
        .. lots.Rows.Select(OfLot),
    ];

    private Found OfScenario(Scenario scenario) => new(texts["find.scenario"], scenario.Name, () =>
    {
        pages.Show(StudioPage.Scenario);
        selection.Select(new SelectedScenario(scenario.Id));
    });

    private Found OfEndpoint(Endpoint endpoint)
    {
        var isHost = endpoint.Role == EndpointRole.Host;

        return new Found(texts[isHost ? "find.host" : "find.machine"], endpoint.Name, () =>
        {
            selection.Select(new SelectedEndpoint(endpoint.Id));
            floor.FlyTo(endpoint.Id);

            if (!isHost)
            {
                pages.Show(StudioPage.Machine);
            }
        })
        {
            Detail = isHost ? string.Empty : endpoint.Definition.Model,
        };
    }

    private Found OfLink(Link link, SimulationProject project) => new(
        texts["find.link"],
        $"{Name(link.Host.Endpoint)} ↔ {Name(link.Equipment.Endpoint)}",
        () => selection.Select(new SelectedLink(link.Id)))
    {
        Detail = link.Transport is TcpTransport tcp ? $"{tcp.Address}:{tcp.Port}" : string.Empty,
    };

    private IEnumerable<Found> OfDefinition(Endpoint endpoint)
    {
        var has = endpoint.Definition;

        return
        [
            .. has.Events.Select(item => Of("event", item.Name, "CEID", item.Id, MachinePart.Event)),
            .. has.Alarms.Select(item => Of("alarm", item.Text, "ALID", item.Id, MachinePart.Alarm)),
            .. has.Commands.Select(item => Of("remote", item.Name, "RCMD", item.Name, MachinePart.Command)),
            .. has.Variables.Select(item => Of("variable", item.Name, "VID", item.Id, MachinePart.Variable)),
            .. has.Constants.Select(item => Of("constant", item.Name, "ECID", item.Id, MachinePart.Constant)),
            .. has.Reports.Select(item => Of("report", $"RPTID {item.Id}", string.Empty, item.Id, MachinePart.Report)),
        ];

        Found Of(string what, string name, string number, ParameterValue id, MachinePart part) => new(texts[$"find.{what}"], name, () =>
        {
            selection.Select(new SelectedEndpoint(endpoint.Id));
            machine.Show(part, id);
            pages.Show(StudioPage.Machine);
        })
        {
            Number = $"{number} {id}",
            Detail = number.Length > 0 && part != MachinePart.Command ? $"{number} {id} · {endpoint.Name}" : endpoint.Name,
        };
    }

    private Found OfKept(MessageTemplate message) => new(texts["find.kept"], message.Id.Value, () =>
    {
        pages.Show(StudioPage.Messages);
        messages.SelectedKept = message.Id.Value;
    })
    {
        Also = message.Sml,
    };

    private Found OfProduct(Product product) => new(texts["find.product"], product.Name, () =>
    {
        pages.Show(StudioPage.Production);
        production.Show(product.Id);
    })
    {
        Also = string.Join(' ', product.Route.Select(step => step.Name)),
    };

    private Found OfLot(LotRow lot) => new(texts["find.lot"], lot.Id, () =>
    {
        pages.Show(StudioPage.Lots);
        lots.Selected = lot;
    })
    {
        Detail = $"{lot.Product} · {lot.StateText}",
    };

    private Found OfCustomer(CustomerProfile customer) => new(texts["find.customer"], customer.Name, () => desk.ShowAs(customer.Id));

    private string Name(Id<Endpoint> id) => desk.Project?.FindEndpoint(id)?.Name ?? id.Value;
}
