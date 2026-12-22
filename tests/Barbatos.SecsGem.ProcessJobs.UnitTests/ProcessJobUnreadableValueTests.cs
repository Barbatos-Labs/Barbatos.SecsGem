// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ProcessJobs.UnitTests;

/// <summary>An attribute value this end cannot read is refused, and changes nothing.</summary>
/// <remarks>
/// Four of the five settable attributes had an answer for a value nobody could read, and it was a
/// value a host may ask for: no tuning, starts itself, arrival sequence, pause event nought.
/// </remarks>
public class ProcessJobUnreadableValueTests
{
    private static (ProcessJobManager Manager, ProcessJobObjectProvider Provider) Loaded()
    {
        var manager = new ProcessJobManager();

        Assert.True(manager.Create(
            "PJ-1",
            "RECIPE-7",
            ["W01"],
            startsAutomatically: false,
            ProcessJobRecipeMethod.WithVariableTuning,
            ProcessJobMaterialOrder.ListedSequence,
            pauseEventId: 4001).IsAccepted);

        return (manager, new ProcessJobObjectProvider(manager));
    }

    private static void AssertUntouched(ProcessJobManager manager)
    {
        var job = manager.Find("PJ-1")!;

        Assert.Equal("RECIPE-7", job.RecipeId);
        Assert.False(job.StartsAutomatically);
        Assert.Equal(ProcessJobRecipeMethod.WithVariableTuning, job.RecipeMethod);
        Assert.Equal(ProcessJobMaterialOrder.ListedSequence, job.MaterialOrder);
        Assert.Equal(4001u, job.PauseEventId);
    }

    private static async Task<ObjectAcknowledgement> SetAsync(
        ProcessJobObjectProvider provider,
        string specification,
        CancellationToken token,
        params (string Name, SecsItem Value)[] attributes)
        => Assert.Single(await provider.SetAttributesAsync(
            new ObjectAttributeWrite
            {
                Objects = [specification],
                Attributes = [.. attributes.Select(pair => new ObjectAttribute { Name = pair.Name, Value = pair.Value })],
            },
            token)).Acknowledgement;

    private static SecsItem Shape(string shape) => shape switch
    {
        "a number" => SecsItem.U4(7),
        "a list" => SecsItem.L(SecsItem.U1(1)),
        "nought" => SecsItem.U1(0),
        "a code nobody defined" => SecsItem.U1(9),
        "a negative number" => SecsItem.I4(-1),
        "a float" => SecsItem.F4(1f),
        "a word" => SecsItem.A("NO"),
        "several numbers" => SecsItem.U1(1, 2),
        "several flags" => SecsItem.Boolean(true, false),
        "no flag" => SecsItem.Boolean(),
        "nothing" => SecsItem.A(string.Empty),
        "past any U4" => SecsItem.U8(4294967296ul),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    [Theory(Timeout = 15_000)]
    [InlineData("PPID", "a number")]
    [InlineData("PPID", "a list")]
    [InlineData("PPID", "nothing")]
    [InlineData("PRRECIPEMETHOD", "nought")]
    [InlineData("PRRECIPEMETHOD", "a code nobody defined")]
    [InlineData("PRRECIPEMETHOD", "a word")]
    [InlineData("PRRECIPEMETHOD", "a list")]
    [InlineData("PRRECIPEMETHOD", "nothing")]
    [InlineData("PRRECIPEMETHOD", "several numbers")]
    [InlineData("PRPROCESSSTART", "a word")]
    [InlineData("PRPROCESSSTART", "a list")]
    [InlineData("PRPROCESSSTART", "a float")]
    [InlineData("PRPROCESSSTART", "a negative number")]
    [InlineData("PRPROCESSSTART", "several flags")]
    [InlineData("PRPROCESSSTART", "no flag")]
    [InlineData("PRPROCESSSTART", "nothing")]
    [InlineData("PRMTRLORDER", "nought")]
    [InlineData("PRMTRLORDER", "a code nobody defined")]
    [InlineData("PRMTRLORDER", "a word")]
    [InlineData("PRMTRLORDER", "a list")]
    [InlineData("PRPAUSEEVENTID", "a word")]
    [InlineData("PRPAUSEEVENTID", "a list")]
    [InlineData("PRPAUSEEVENTID", "a negative number")]
    [InlineData("PRPAUSEEVENTID", "past any U4")]
    [InlineData("PRPAUSEEVENTID", "several numbers")]
    public async Task A_value_that_cannot_be_read_is_refused_and_leaves_the_job_alone(string name, string shape)
    {
        var token = TestContext.Current.CancellationToken;
        var (manager, provider) = Loaded();

        Assert.Equal(ObjectAcknowledgement.Error, await SetAsync(provider, "PJ-1", token, (name, Shape(shape))));
        AssertUntouched(manager);

        // The ones before it are not written either.
        Assert.Equal(
            ObjectAcknowledgement.Error,
            await SetAsync(
                provider,
                "PJ-1",
                token,
                ("PRPAUSEEVENTID", SecsItem.U4(5)),
                ("PRMTRLORDER", SecsItem.U1(1)),
                (name, Shape(shape))));

        AssertUntouched(manager);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_pause_event_beside_a_recipe_the_running_job_refuses_is_not_set()
    {
        var token = TestContext.Current.CancellationToken;
        var (manager, provider) = Loaded();

        Assert.True(manager.BeginSetup("PJ-1").IsAccepted);

        // A running job takes a pause event and not a recipe, so the two in one set used to leave
        // the first behind and answer Error.
        Assert.Equal(
            ObjectAcknowledgement.Error,
            await SetAsync(
                provider,
                "PJ-1",
                token,
                ("PRPAUSEEVENTID", SecsItem.U4(5)),
                ("PPID", SecsItem.A("RECIPE-9"))));

        AssertUntouched(manager);

        Assert.Equal(
            ObjectAcknowledgement.Successful,
            await SetAsync(provider, "PJ-1", token, ("PRPAUSEEVENTID", SecsItem.U4(5))));

        Assert.Equal(5u, manager.Find("PJ-1")!.PauseEventId);
    }

    [Fact(Timeout = 15_000)]
    public async Task Every_value_that_reads_is_written_and_a_pause_event_of_nought_is_one()
    {
        var token = TestContext.Current.CancellationToken;
        var (manager, provider) = Loaded();

        Assert.Equal(
            ObjectAcknowledgement.Successful,
            await SetAsync(
                provider,
                "PJ-1",
                token,
                ("PPID", SecsItem.A("RECIPE-9")),
                ("PRRECIPEMETHOD", SecsItem.A("1")),
                ("PRPROCESSSTART", SecsItem.I2(4)),
                ("PRMTRLORDER", SecsItem.U8(2)),
                ("PRPAUSEEVENTID", SecsItem.U1(0))));

        var job = manager.Find("PJ-1")!;

        Assert.Equal("RECIPE-9", job.RecipeId);
        Assert.True(job.StartsAutomatically);
        Assert.Equal(ProcessJobRecipeMethod.WithoutVariableTuning, job.RecipeMethod);
        Assert.Equal(ProcessJobMaterialOrder.MaximizeThroughput, job.MaterialOrder);
        Assert.Equal(0u, job.PauseEventId);
    }
}
