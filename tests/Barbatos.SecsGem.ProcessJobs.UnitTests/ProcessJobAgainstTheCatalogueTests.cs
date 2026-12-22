// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Catalog;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ProcessJobs.UnitTests;

/// <summary>Everything both ends send, held against the catalogue: the body, the formats and the codes.</summary>
/// <remarks>
/// The two ends share one codec, so they agree with each other whatever it writes. For a hundred
/// chapters they agreed that S16F5 asked for a job's status and S16F25 bound its material, and neither
/// was what anybody else's machine meant.
/// </remarks>
public sealed class ProcessJobAgainstTheCatalogueTests
{
    [Fact(Timeout = 15_000)]
    public async Task Everything_both_ends_send_fits_its_row()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ProcessJobPair.Start();
        await pair.OpenAsync();

        ProcessJobDefinition Definition(string? id, ProcessJobMaterial material, params uint[] pauses) => new()
        {
            ProcessJobId = id,
            RecipeId = "RECIPE-7",
            Material = material,
            RecipeMethod = ProcessJobRecipeMethod.WithVariableTuning,
            Parameters = [new("TEMP", "250"), new("PRESSURE", SecsItem.F8(1.5))],
            PauseEventIds = pauses,
        };

        var slots = ProcessJobMaterial.InCarriers(new ProcessJobCarrier("CAR-1", [1, 2]), new ProcessJobCarrier("CAR-2"));
        var wafers = ProcessJobMaterial.Substrates("W01", "W02");

        await pair.Host.InquireAsync(1, 9_000, token);
        await pair.Host.CreateUnnamedAsync(Definition(null, wafers), token);
        await pair.Host.CreateAsync(Definition("PJ-1", slots, 7, 8), token);
        await pair.Host.CreateAsync(Definition("PJ-1", wafers), token);
        await pair.Host.CreateAllAsync([Definition("PJ-1", slots, 7), Definition("PJ-2", wafers)], token);
        await pair.Host.CommandAsync("PJ-1", "TELEPORT", cancellationToken: token);
        await pair.Host.CommandAsync("PJ-1", ProcessJobCommands.Cancel, [new("REASON", "x")], token);
        await pair.Host.SetRecipeVariablesAsync("PJ-1", [new("TEMP", "300")], token);
        await pair.Host.SetRecipeVariablesAsync("PJ-404", [new("TEMP", "300")], token);
        await pair.Host.SetStartMethodAsync(["PJ-1", "PJ-404"], false, token);
        await pair.Host.SetMaterialOrderAsync(ProcessJobMaterialOrder.ListedSequence, token);
        await pair.Host.ListAsync(token);
        await pair.Host.GetSpaceAsync(token);
        await pair.Host.DequeueAsync(["PJ-1", "PJ-404"], token);
        await pair.Equipment.AlertAsync("PJ-1", ProcessJobMilestone.Setup, cancellationToken: token);
        await pair.Equipment.AlertAsync(
            "PJ-1",
            ProcessJobMilestone.Complete,
            [new(ServiceErrorCodes.JobStopped, "stopped."), new(null, string.Empty)],
            token);
        await pair.Equipment.NotifyAsync(
            "PJ-1",
            ProcessJobEvent.StateChange,
            [new(1, SecsItem.U1(4)), new(2, SecsItem.L(SecsItem.A("x")))],
            token);

        Assert.Empty(pair.Witness.Mismatches);
        Assert.Empty(pair.Witness.NeverFilled);
        Assert.Empty(pair.Witness.EmptyInAnotherFormat);

        // Every message of the stream but three pairs: the duplicate create, whose body nobody has
        // published, and the control job's command, which another package answers.
        Assert.True(SecsCatalog.TryGetStream(16, out var stream));
        Assert.Equal(
            stream!.Messages.Select(row => row.Function).Where(function => function is not (0 or 13 or 14 or 27 or 28)).Order(),
            pair.Witness.Seen.Select(one => one.Function).Distinct().Order());
    }

    [Theory]
    [InlineData("PRSTATE", typeof(ProcessJobState))]
    [InlineData("PRRECIPEMETHOD", typeof(ProcessJobRecipeMethod))]
    [InlineData("PRMTRLORDER", typeof(ProcessJobMaterialOrder))]
    [InlineData("MF", typeof(ProcessJobMaterialFormat))]
    [InlineData("GRANT", typeof(ProcessJobGrant))]
    [InlineData("PRJOBMILESTONE", typeof(ProcessJobMilestone))]
    [InlineData("PREVENTID", typeof(ProcessJobEvent))]
    public void Every_code_is_one_its_item_prints_and_none_is_missing(string name, Type codes)
    {
        Assert.True(SecsCatalog.TryGetDataItem(name, out var item));

        var printed = item!.Codes
            .Where(code => !code.Meaning.Contains("eserved", StringComparison.Ordinal))
            .Select(code => code.Value)
            .ToArray();

        var mine = Enum.GetValues(codes).Cast<object>()
            .Where(code => code is not ProcessJobGrant.Other)
            .Select(code => ((byte)code).ToString(System.Globalization.CultureInfo.InvariantCulture))
            .ToArray();

        Assert.Equal(printed, mine);
    }

    /// <summary>The words beside the numbers, so that no two of them have changed places.</summary>
    [Theory]
    [InlineData("PRSTATE", 0, "ueued")]
    [InlineData("PRSTATE", 1, "etting")]
    [InlineData("PRSTATE", 2, "aiting")]
    [InlineData("PRSTATE", 3, "rocessing")]
    [InlineData("PRSTATE", 4, "omplete")]
    [InlineData("PRSTATE", 6, "ausing")]
    [InlineData("PRSTATE", 7, "aused")]
    [InlineData("PRSTATE", 8, "topping")]
    [InlineData("PRSTATE", 9, "borting")]
    [InlineData("PRRECIPEMETHOD", 1, "only")]
    [InlineData("PRRECIPEMETHOD", 2, "tuning")]
    [InlineData("PRMTRLORDER", 1, "rriv")]
    [InlineData("PRMTRLORDER", 2, "hroughput")]
    [InlineData("MF", 1, "afer")]
    [InlineData("MF", 2, "assette")]
    [InlineData("MF", 7, "ot")]
    [InlineData("MF", 13, "arrier")]
    [InlineData("MF", 14, "ubstrate")]
    [InlineData("GRANT", 1, "usy")]
    [InlineData("GRANT", 2, "pace")]
    [InlineData("GRANT", 3, "uplicate")]
    [InlineData("PRJOBMILESTONE", 1, "etup")]
    [InlineData("PRJOBMILESTONE", 2, "rocessing")]
    [InlineData("PRJOBMILESTONE", 3, "rocessing complete")]
    [InlineData("PRJOBMILESTONE", 4, "ob complete")]
    [InlineData("PRJOBMILESTONE", 5, "aiting")]
    [InlineData("PREVENTID", 1, "aiting")]
    [InlineData("PREVENTID", 2, "tate")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.UnknownObjectInstance, "instance")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.SyntaxError, "yntax")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.ObjectIdentifierInUse, "in use")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.ParametersImproperlySpecified, "improperly")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.InsufficientParameters, "nsufficient")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.UnsupportedOption, "nsupported")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.Busy, "usy")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.CommandNotValidForState, "state")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.JobAborted, "bort")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.JobStopped, "stop")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.JobCancelled, "ancel")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.InvalidCommand, "nvalid command")]
    public void Every_code_this_package_acts_on_means_what_its_item_says(string name, int code, string word)
    {
        Assert.True(SecsCatalog.TryGetDataItem(name, out var item));

        var text = code.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var printed = Assert.Single(item!.Codes, one => one.Value == text);

        Assert.Contains(word, printed.Meaning, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_commands_are_the_six_the_item_prints()
    {
        Assert.True(SecsCatalog.TryGetDataItem("PRCMDNAME", out var item));

        Assert.Equal(
            item!.Codes.Select(code => code.Value).Order(StringComparer.Ordinal),
            new[]
            {
                ProcessJobCommands.Start,
                ProcessJobCommands.Pause,
                ProcessJobCommands.Resume,
                ProcessJobCommands.Stop,
                ProcessJobCommands.Abort,
                ProcessJobCommands.Cancel,
            }.Order(StringComparer.Ordinal));
    }
}
