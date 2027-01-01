// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Runtime.CompilerServices;
using Barbatos.SecsGem;
using Barbatos.SecsGem.Catalog;
using Barbatos.SecsGem.Serialization.Sml;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.SecsGem;

/// <summary>Reads the messages that somebody wrote, and holds them against the catalogue.</summary>
internal sealed class MessageCheck : IProjectCheck
{
    /// <summary>What was found in a text. A text that no edit has touched is the same object, so it is read once.</summary>
    private readonly ConditionalWeakTable<string, Finding> _read = [];

    public IEnumerable<Issue> Check(SimulationProject project)
    {
        foreach (var template in project.Messages)
        {
            if (Read(template.Sml, new IssueLocation { Member = $"messages/{template.Id}" }) is { } issue)
            {
                yield return issue;
            }
        }

        foreach (var scenario in project.Scenarios)
        {
            foreach (var node in scenario.Nodes)
            {
                if (node.Type is "message.send" or "message.reply"
                    && node["sml"] is TextValue { Text.Length: > 0 } sml
                    && Read(sml.Text, new IssueLocation { Scenario = scenario.Id, Node = node.Id, Member = "sml" }) is { } issue)
                {
                    yield return issue;
                }
            }
        }
    }

    private Issue? Read(string sml, IssueLocation where)
    {
        var finding = _read.GetValue(sml, static text => Look(text));
        return finding.Kind?.At(where, finding.Arguments);
    }

    private static Finding Look(string sml)
    {
        try
        {
            // As it could be for a lot, for what is in braces.
            using var message = SmlConvert.ParseSml(Blanks.Sample(sml));

            return SecsCatalog.TryGetMessage(message.S, message.F, out var known) && known?.FindMismatch(message) is { } difference
                ? new Finding(IssueKinds.DiffersFromCatalogue, ("message", $"S{message.S}F{message.F}"), ("difference", difference))
                : new Finding(null);
        }
        catch (SecsException exception)
        {
            return new Finding(IssueKinds.BadSml, ("error", exception.Message));
        }
    }

    private sealed class Finding(IssueKind? kind, params (string Name, string Value)[] arguments)
    {
        public IssueKind? Kind => kind;

        public (string Name, string Value)[] Arguments => arguments;
    }
}
