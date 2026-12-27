// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Catalog;
using Barbatos.SecsGem.Serialization.Sml;
using Barbatos.SecsGemStudio.Simulation;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGemStudio.SecsGem.UnitTests;

/// <summary>The messages that somebody can choose from.</summary>
public sealed class CatalogueTests
{
    private readonly IMessageCatalogue _catalogue = new ServiceCollection().AddSimulation().AddStudioSecsGem().BuildServiceProvider().GetRequiredService<IMessageCatalogue>();

    [Fact]
    public void ItHasWhatTheStandardsHave()
    {
        Assert.Equal(SecsCatalog.Messages.Count, _catalogue.Messages.Count);
        var command = _catalogue.Messages.Single(message => message.Key == "S2F41");
        Assert.True(command.IsPrimary);
        Assert.Equal(MessageSender.Host, command.Sender);
        Assert.Contains("RCMD", _catalogue.Sample(command), StringComparison.Ordinal);
    }

    /// <summary>A sample is where somebody begins to write. If that is wrong, all that comes after is.</summary>
    [Fact]
    public void EverySampleIsAsTheCatalogueHasIt()
    {
        Assert.All(_catalogue.Messages, info =>
        {
            using var message = SmlConvert.ParseSml(_catalogue.Sample(info));
            Assert.Equal((info.Stream, info.Function), (message.S, message.F));
            Assert.Null(SecsCatalog.Messages.Single(known => known.Stream == info.Stream && known.Function == info.Function).FindMismatch(message));
        });
    }
}
