// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.Catalog;

namespace Barbatos.SecsGem.ControlJobs.UnitTests;

/// <summary>The commands against <c>CTLJOBCMD</c>, the item S16F27 carries.</summary>
public class ControlJobCommandsAgreeWithTheReferenceTests
{
    [Fact]
    public void The_eight_commands_are_the_ones_the_item_prints()
    {
        Assert.True(SecsCatalog.TryGetDataItem("CTLJOBCMD", out var item));
        Assert.Equal([SecsFormat.U1], item!.Formats);
        Assert.Equal<byte[]>([16], [.. item.Streams]);

        Assert.True(item.AreCodesConfirmed);

        Assert.Equal(
            item.Codes.Select(code => (code.Value, code.Meaning.Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant())),
            Enum.GetValues<ControlJobCommand>().Select(command =>
                (((byte)command).ToString(CultureInfo.InvariantCulture), command.ToString().ToUpperInvariant())));

        // Selecting is none of them: a machine takes the next job by itself in E94, and a host that wants
        // another one first moves it to the head of the queue.
        Assert.DoesNotContain(item.Codes, static code => string.Equals(code.Meaning, "Select", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(ControlJobCommand.Start)]
    [InlineData(ControlJobCommand.Pause)]
    [InlineData(ControlJobCommand.Resume)]
    [InlineData(ControlJobCommand.Cancel)]
    [InlineData(ControlJobCommand.Deselect)]
    [InlineData(ControlJobCommand.Stop)]
    [InlineData(ControlJobCommand.Abort)]
    [InlineData(ControlJobCommand.HeadOfQueue)]
    public void Each_command_reaches_the_state_machine_rather_than_the_refusal(ControlJobCommand command)
    {
        // Whether the machine then agrees is E94's business; what must not happen is this package
        // having a command it does not know.
        var manager = new ControlJobManager();
        Assert.True(manager.Create("CJ-1", ["LOT-1"]).IsAccepted);

        Assert.DoesNotContain(
            "is not a command this equipment knows",
            manager.Command("CJ-1", command).Reason,
            StringComparison.Ordinal);
    }
}
