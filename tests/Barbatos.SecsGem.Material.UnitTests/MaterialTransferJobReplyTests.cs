// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Material.UnitTests;

/// <summary>S4F20 mints the identifier every later message names the job by.</summary>
public sealed class MaterialTransferJobReplyTests
{
    private static readonly MaterialTransferJobRequest Request = new()
    {
        JobName = "JOB",
        Link = new MaterialHandoffLink { Link = "LINK-1", Role = MaterialHandoffRole.Source },
    };

    private static async Task<MaterialPair> AnsweringAsync(Func<SecsItem> jobId)
    {
        var pair = MaterialPair.Start(equipmentAnswer: _ => new SecsMessage(4, 20, replyExpected: false)
        {
            Item = SecsItem.L(jobId(), SecsItem.A("OK"), SecsItem.U4(12u), SecsItem.A("queued")),
        });

        await pair.OpenAsync();
        return pair;
    }

    [Theory(Timeout = 15_000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_job_named_by_something_that_is_not_text_is_said_with_what_came_beside_it(bool list)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await AnsweringAsync(() => list ? SecsItem.L(SecsItem.A("TJ-1")) : SecsItem.U4(7));

        var thrown = await Assert.ThrowsAsync<SecsException>(async () => await pair.HostJobs.CreateAsync(Request, token));

        Assert.Contains("TRJOBID", thrown.Message, StringComparison.Ordinal);
        Assert.Contains("TRACK=OK ERRCODE=12: queued", thrown.Message, StringComparison.Ordinal);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("TJ-1")]
    [InlineData("")]
    public async Task A_name_the_machine_wrote_is_returned_and_so_is_an_empty_one(string jobId)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await AnsweringAsync(() => jobId.Length == 0 ? SecsItem.L() : SecsItem.A(jobId));

        var (named, result) = await pair.HostJobs.CreateAsync(Request, token);

        Assert.Equal(jobId, named);
        Assert.Equal("OK", result.Acknowledgement);
    }
}
