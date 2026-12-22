// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.Catalog;

namespace Barbatos.SecsGem.ControlJobs.UnitTests;

/// <summary>The commands against <c>CTLJOBCMD</c>, the item S16F27 carries: the numbers and the words.</summary>
public class ControlJobCommandsAgreeWithTheReferenceTests
{
    [Fact]
    public void The_eight_commands_are_the_ones_the_item_prints()
    {
        Assert.True(SecsCatalog.TryGetDataItem("CTLJOBCMD", out var item));
        Assert.Equal([SecsFormat.U1], item!.Formats);
        Assert.Equal<byte[]>([16], [.. item.Streams]);

        // Read by this library and confirmed by no second source, so the numbers are to be checked.
        Assert.False(item.AreCodesConfirmed);

        Assert.Equal(
            item.Codes.Select(code => (code.Value, code.Meaning.Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant())),
            Enum.GetValues<ControlJobCommand>().Select(command =>
                (((byte)command).ToString(CultureInfo.InvariantCulture), command.ToString().ToUpperInvariant())));

        Assert.Equal(
            Enum.GetValues<ControlJobCommand>().Select(command => command.ToString().ToUpperInvariant()),
            [
                ControlJobCommands.Start,
                ControlJobCommands.Pause,
                ControlJobCommands.Resume,
                ControlJobCommands.Cancel,
                ControlJobCommands.Deselect,
                ControlJobCommands.Stop,
                ControlJobCommands.Abort,
                ControlJobCommands.HeadOfQueue,
            ]);

        // SELECT is this package's own: a machine selects the next job by itself in E94, and a
        // host that wants another one first moves it to the head of the queue.
        Assert.DoesNotContain(
            item.Codes,
            code => string.Equals(code.Meaning, ControlJobCommands.Select, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(ControlJobCommands.Start)]
    [InlineData(ControlJobCommands.Pause)]
    [InlineData(ControlJobCommands.Resume)]
    [InlineData(ControlJobCommands.Cancel)]
    [InlineData(ControlJobCommands.Deselect)]
    [InlineData(ControlJobCommands.Stop)]
    [InlineData(ControlJobCommands.Abort)]
    [InlineData(ControlJobCommands.HeadOfQueue)]
    [InlineData(ControlJobCommands.Select)]
    public void Each_command_reaches_the_state_machine_rather_than_the_refusal(string command)
    {
        // Whether the machine then agrees is E94's business; what must not happen is this package
        // having a constant it does not know.
        var manager = new ControlJobManager();
        Assert.True(manager.Create("CJ-1", ["LOT-1"]).IsAccepted);

        Assert.DoesNotContain(
            "is not a command this equipment knows",
            manager.Command("CJ-1", command).Reason,
            StringComparison.Ordinal);
    }
}
