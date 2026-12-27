// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Presentation.Inspector;
using Barbatos.SecsGemStudio.Presentation.Machines;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>The fields on the right, and the tables of a machine.</summary>
public sealed class InspectorTests
{
    public static TheoryData<string, ParameterValue> Typed => new()
    {
        { "4", 4 },
        { "1.5", 1.5m },
        { "1,5", 1.5m },
        { "\"4\"", "4" },
        { "LOT-001", "LOT-001" },
        { "$lot", new VariableValue("lot") },
        { "true", true },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Typed))]
    public Task WhatIsTypedIsReadAsWhatItLooksLike(string typed, ParameterValue value) => Desk.SampleAsync(desk =>
    {
        Field<TextParameterViewModel>(Page(desk, "same-lot"), "right").Text = typed;
        Assert.Equal(value, desk.Scenario.FindNode(new("same-lot"))!["right"]);
    });

    [Fact(Timeout = 15_000)]
    public Task AFieldChangesTheProject() => Desk.SampleAsync(desk =>
    {
        var field = Field<TextParameterViewModel>(Page(desk, "ended"), "seconds");
        Assert.Equal("60", field.Text);

        field.Text = "30";
        Assert.Equal(30, desk.Scenario.FindNode(new("ended"))!["seconds"]);

        // The page is the same one, or whoever types would lose the place.
        Assert.Same(field, Field<TextParameterViewModel>((NodePage)desk.Inspector.Page!, "seconds"));

        desk.Shell.UndoCommand.Execute(null);
        Assert.Equal("60", field.Text);
    });

    /// <summary>What does not fit is not taken over: the project never holds half a number.</summary>
    [Fact(Timeout = 15_000)]
    public Task WhatDoesNotFitIsSaidAtTheField() => Desk.SampleAsync(async desk =>
    {
        var field = Field<TextParameterViewModel>(Page(desk, "etch"), "seconds");
        field.Text = "soon";
        Assert.Equal(field.Hint, field.Problem);
        Assert.Equal(3, desk.Scenario.FindNode(new("etch"))!["seconds"]);

        // Nothing at all is taken over, and that is wrong because the step needs it.
        field.Text = string.Empty;
        await Desk.UntilAsync(() => desk.Issues.Errors == 1);
        Assert.NotNull(field.Problem);
        Assert.True(desk.Node("etch").HasError);
        Assert.False(desk.Node("send").HasError);

        field.Text = "3";
        await Desk.UntilAsync(() => desk.Issues.IsClean);
        Assert.Null(field.Problem);
        Assert.False(desk.Node("etch").HasError);
    });

    [Fact(Timeout = 15_000)]
    public Task ListsAreBuiltFromWhatTheMachineHas() => Desk.SampleAsync(desk =>
    {
        var events = Field<ChecklistParameterViewModel>(Page(desk, "enable"), "events");
        Assert.Equal([(101u, true), (102u, true)], events.Items.Select(item => (item.Id, item.IsChecked)));

        events.Items[0].IsChecked = false;
        Assert.Equal(new ListValue([102]), desk.Scenario.FindNode(new("enable"))!["events"]);
    });

    [Fact(Timeout = 15_000)]
    public Task ACommandHasTheFieldsThatTheMachineSays() => Desk.SampleAsync(desk =>
    {
        var parameters = Field<PairsParameterViewModel>(Page(desk, "send"), "parameters");
        var row = Assert.Single(parameters.Rows);
        Assert.Equal(("LOTID", "$lot"), (row.Name, row.Value));

        row.Value = "LOT-7";
        var sent = (ListValue)desk.Scenario.FindNode(new("send"))!["parameters"]!;
        Assert.Equal("LOT-7", ((TextValue)((GroupValue)sent.Items[0])["value"]!).Text);
    });

    [Fact(Timeout = 15_000)]
    public Task ALinkIsChangedAtBothEnds() => Desk.SampleAsync(async desk =>
    {
        desk.Selection.Select(desk.Tree.Links[0].Target);
        var page = Assert.IsType<LinkPage>(desk.Inspector.Page);
        Assert.NotNull(page);

        var link = desk.Project.Project!.Links[0];
        desk.Project.Apply("edit.link", new Barbatos.SecsGemStudio.Editing.ChangeLink(link with { Host = link.Host with { DeviceId = 2 } }));
        await Desk.UntilAsync(() => desk.Issues.Rows.Count > 0);
        Assert.Contains(desk.Issues.Rows, row => row.Code == "SGS1002");
    });

    [Fact(Timeout = 15_000)]
    public Task ARowOfAMachineIsTakenOverWhenItSaysEnough() => Desk.SampleAsync(desk =>
    {
        var table = desk.Machine.Events;
        Assert.Equal("ETCH-01", desk.Machine.Name);
        table.AddCommand.Execute(null);

        var row = Assert.IsType<EventRow>(table.Selected);
        Assert.Equal(("103", "Event"), (row.Id, row.Name));
        Assert.Equal(3, Events().Count);

        row.Id = "";
        Assert.True(row.IsWrong);
        Assert.Equal(103u, Events()[2].Id);

        row.Id = "7";
        row.Name = "LotAborted";
        row.Variables = "2001, 1001";
        Assert.False(row.IsWrong);
        Assert.Equal(new EventDefinition { Id = 7, Name = "LotAborted", Variables = [2001, 1001], IsEnabledByDefault = Events()[2].IsEnabledByDefault }, Events()[2]);

        // The row that somebody types in stays while the project changes under it.
        Assert.Same(row, table.Rows[2]);

        table.RemoveCommand.Execute(null);
        Assert.Equal(2, Events().Count);

        ValueList<EventDefinition> Events() => desk.Project.Project!.FindEndpoint(new("etch-01"))!.Definition.Events;
    });

    [Fact(Timeout = 15_000)]
    public Task AValueHasToGoIntoItsFormat() => Desk.SampleAsync(desk =>
    {
        var row = Assert.IsType<ConstantRow>(desk.Machine.Constants.Rows[0]);
        row.Value = "abc";
        Assert.True(row.IsWrong);
        row.Value = "250";
        Assert.False(row.IsWrong);
        Assert.Equal((ParameterValue)250, desk.Project.Project!.FindEndpoint(new("etch-01"))!.Definition.Constants[0].Value);
    });

    private static NodePage Page(Desk desk, string node)
    {
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new(node)]));
        return Assert.IsType<NodePage>(desk.Inspector.Page);
    }

    private static T Field<T>(NodePage page, string name)
        where T : ParameterViewModel => Assert.IsType<T>(page.Parameters.Single(parameter => parameter.Definition.Name == name));
}
