// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Catalog;

namespace Barbatos.SecsGem.ControlJobs.UnitTests;

/// <summary><see cref="ControlJobCommands"/> against <c>CTLJOBCMD</c>, the item S16F27 carries.</summary>
/// <remarks>
/// The item is a number and this package's commands are words, because the messages this package
/// listens to were built from a source that had S16F27 as free text. The two are compared by
/// meaning here; carrying the number is the business of the chapter that rewrites stream 16.
/// </remarks>
public class ControlJobCommandsAgreeWithTheReferenceTests
{
    [Fact]
    public void Seven_of_the_eight_commands_are_named_the_way_the_item_names_them()
    {
        Assert.True(SecsCatalog.TryGetDataItem("CTLJOBCMD", out var item));
        Assert.Equal([SecsFormat.U1], item!.Formats);
        Assert.Equal<byte[]>([16], [.. item.Streams]);

        // Read by this library and confirmed by no second source, so the numbers are to be checked.
        Assert.False(item.AreCodesConfirmed);

        Assert.Equal<string[]>(
            [
                ControlJobCommands.Start,
                ControlJobCommands.Pause,
                ControlJobCommands.Resume,
                ControlJobCommands.Cancel,
                ControlJobCommands.Deselect,
                ControlJobCommands.Stop,
                ControlJobCommands.Abort,
                "HEAD OF QUEUE",
            ],
            [.. item.Codes.Select(code => code.Meaning.ToUpperInvariant())]);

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
