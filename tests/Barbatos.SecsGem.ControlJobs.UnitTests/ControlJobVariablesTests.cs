// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ControlJobs.UnitTests;

/// <summary>What a host reads when it asks a machine for the variables E94 names.</summary>
public sealed class ControlJobVariablesTests
{
    [Fact]
    public void The_queue_is_read_with_the_next_job_first()
    {
        var manager = new ControlJobManager { QueueSpace = 3 };
        var variables = new ControlJobVariables(manager);

        Assert.Equal(SecsItem.L(), variables.QueuedCJobs());
        Assert.Equal(SecsItem.U2(3), variables.QueueAvailableSpace());

        Assert.True(manager.Create("CJ-1", new ControlJobProperties()).IsAccepted);
        Assert.True(manager.Create("CJ-2", new ControlJobProperties()).IsAccepted);
        Assert.True(manager.MoveToHead("CJ-2").IsAccepted);

        Assert.Equal(SecsItem.L(SecsItem.A("CJ-2"), SecsItem.A("CJ-1")), variables.QueuedCJobs());
        Assert.Equal(SecsItem.U2(1), variables.QueueAvailableSpace());

        // One that has its turn waits no longer.
        Assert.True(manager.Select("CJ-2").IsAccepted);
        Assert.Equal(SecsItem.L(SecsItem.A("CJ-1")), variables.QueuedCJobs());
        Assert.Equal(SecsItem.U2(2), variables.QueueAvailableSpace());
    }

    [Fact]
    public void A_queue_without_a_limit_has_room_for_as_many_as_the_number_can_say()
        => Assert.Equal(SecsItem.U2(ushort.MaxValue), new ControlJobVariables(new ControlJobManager()).QueueAvailableSpace());

    [Fact]
    public void There_is_a_machine_to_read()
        => Assert.Throws<ArgumentNullException>(static () => new ControlJobVariables(null!));
}
