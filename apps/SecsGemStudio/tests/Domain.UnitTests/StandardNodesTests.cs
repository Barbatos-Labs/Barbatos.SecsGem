// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Reflection;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Domain.UnitTests;

public sealed class StandardNodesTests
{
    public static TheoryData<string> Keys => [.. StandardNodes.Catalog.Types.Select(type => type.Key)];

    [Theory]
    [MemberData(nameof(Keys))]
    public void ATypeHoldsTogether(string key)
    {
        var type = StandardNodes.Catalog.Find(key)!;
        var node = new Node { Id = new("n"), Type = key };
        var ports = type.PortsOf(node);

        Assert.Matches("^[a-z]+\\.[a-z-]+$", type.Key);
        Assert.EndsWith(".", type.Summary, StringComparison.Ordinal);
        Assert.Equal(ports.Count, ports.DistinctBy(port => (port.Name, port.Direction)).Count());
        Assert.Equal(type.Parameters.Count, type.Parameters.DistinctBy(parameter => parameter.Name).Count());
        Assert.All(type.NeedsOneOf, name => Assert.Contains(type.Parameters, parameter => parameter.Name == name));

        foreach (var parameter in type.Parameters)
        {
            Assert.False(parameter.IsRequired && parameter.Default is not null, $"{parameter.Name} is required and has a default.");
            Assert.Equal(parameter.Kind == ParameterKind.Choice, parameter.Choices.Count > 0);
            Assert.True(parameter.Default is null || parameter.Takes(parameter.Default), $"{parameter.Name} does not take its own default.");
            Assert.NotEmpty(parameter.Expected());
        }

        // Which machine is said by the node itself or through a port, and by nothing that has no need of one.
        Assert.True(type.NeedsEndpoint || ports.All(port => port.Kind != PortKind.Endpoint));
        Assert.True(!type.NeedsEndpoint || ports.Any(port => port.Name == NodeType.MachinePort));

        // Whoever can speak for either side says for which one.
        Assert.Equal(type.Side == NodeSide.Either, type.Parameters.Any(parameter => parameter.Name == "from"));
    }

    [Fact]
    public void ASwitchHasAnOutputForEachCase()
    {
        var node = new Node { Id = new("n"), Type = "flow.switch", Parameters = [new("cases", new ListValue(["0,4", "5", "5"]))] };

        Assert.Equal(["in", "value", "otherwise", "case:0,4", "case:5"], StandardNodes.Catalog.Find(node.Type)!.PortsOf(node).Select(port => port.Name));
    }

    [Theory]
    [InlineData(null, 2)]
    [InlineData(3, 3)]
    [InlineData(16, 16)]
    [InlineData(17, 2)]
    [InlineData(1, 2)]
    public void AForkHasAnOutputForEachBranch(int? branches, int outputs)
    {
        var node = new Node { Id = new("n"), Type = "flow.fork", Parameters = branches is { } count ? [new("branches", count)] : [] };

        Assert.Equal(outputs, StandardNodes.Catalog.Find(node.Type)!.PortsOf(node).Count(port => port.Direction == PortDirection.Output));
    }

    [Fact]
    public void TwoTypesWithOneKeyAreRefused()
    {
        var type = StandardNodes.Catalog.Types[0];
        Assert.Throws<ArgumentException>(() => new NodeCatalog([type, type]));
    }

    [Fact]
    public void EveryKindOfIssueIsListedOnceAndHasACodeOfItsOwn()
    {
        var kinds = typeof(IssueKinds).GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(property => property.PropertyType == typeof(IssueKind))
            .Select(property => (IssueKind)property.GetValue(null)!)
            .ToArray();

        Assert.Equal(kinds.Select(kind => kind.Code).Order(), IssueKinds.All.Select(kind => kind.Code).Order());
        Assert.Equal(kinds.Length, kinds.Select(kind => kind.Code).Distinct().Count());
        Assert.All(kinds, kind => Assert.Matches("^SGS[0-9]{4}$", kind.Code));
    }

    [Fact]
    public void AnArgumentWithBracesInItStaysAsItIs()
    {
        var issue = IssueKinds.KindsDiffer.At(IssueLocation.Project, ("from", "{to}"), ("to", "x"));
        Assert.Equal("{to} does not go into x.", issue.Message);
    }
}
