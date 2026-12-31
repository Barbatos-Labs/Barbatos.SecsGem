// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Texts;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Inspector;

/// <summary>A line between two steps: from where to where.</summary>
public sealed partial class EdgePage(Id<Scenario> scenario, Edge edge, ProjectDesk desk, IStudioTexts texts) : InspectorPage
{
    private Scenario? _shown;

    /// <summary>Gets the step and the port that it begins at.</summary>
    public string From => Of(edge.From);

    /// <summary>Gets the step and the port that it ends at.</summary>
    public string To => Of(edge.To);

    internal override bool Refresh(SimulationProject project)
    {
        _shown = project.FindScenario(scenario);

        if (_shown?.Edges.Contains(edge) != true)
        {
            return false;
        }

        OnPropertyChanged(string.Empty);
        return true;
    }

    [RelayCommand]
    private void Remove() => desk.Apply("edit.disconnect", new Disconnect(scenario, edge));

    private string Of(PortRef port) => _shown?.FindNode(port.Node) is { } node ? $"{texts.TitleOf(node)} · {texts.PortName(port.Port)}" : port.ToString();
}
