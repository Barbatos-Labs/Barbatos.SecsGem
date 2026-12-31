// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Messages;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.Finding;

/// <summary>Finds what the standards have: the kinds of steps, and the messages.</summary>
public sealed class CatalogueFinds(NodeCatalog nodes, IMessageCatalogue catalogue, ScenarioGraphViewModel graph, MessagesViewModel messages, StudioPages pages, IStudioTexts texts) : IFindSource
{
    /// <inheritdoc/>
    public IEnumerable<Found> All() => (graph.HasScenario ? nodes.Types.Select(OfType) : []).Concat(catalogue.Messages.Select(OfMessage));

    private Found OfType(NodeType type) => new(texts["find.type"], texts[TextExtensions.NodeName(type.Key)], () =>
    {
        pages.Show(StudioPage.Scenario);
        graph.AddNext(type);
    })
    {
        Detail = type.Messages,
        Category = type.Category,
        Also = $"{type.Key}\n{texts[TextExtensions.NodeSummary(type.Key)]}",
    };

    private Found OfMessage(MessageInfo message) => new(texts["find.message"], $"{message.Key} {message.Name}", () =>
    {
        pages.Show(StudioPage.Messages);
        messages.LookUp(message.Stream, message.Function);
    });
}
