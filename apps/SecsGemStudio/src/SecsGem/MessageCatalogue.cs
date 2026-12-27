// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem;
using Barbatos.SecsGem.Catalog;
using Barbatos.SecsGem.Serialization.Sml;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.SecsGem;

/// <summary>Reads the messages out of the catalogue of the libraries.</summary>
internal sealed class MessageCatalogue : IMessageCatalogue
{
    private readonly Lazy<IReadOnlyList<MessageInfo>> _messages = new(() =>
    [
        .. SecsCatalog.Messages
            .OrderBy(message => message.Stream)
            .ThenBy(message => message.Function)
            .Select(message => new MessageInfo(message.Stream, message.Function, message.Name, SenderOf(message), message.IsPrimary, message.Body.ToString())),
    ]);

    public IReadOnlyList<MessageInfo> Messages => _messages.Value;

    public string Sample(MessageInfo message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var body = SecsCatalog.TryGetMessage(message.Stream, message.Function, out var known) ? Fill(known!.Body) : null;
        using var sample = new SecsMessage(message.Stream, message.Function, known is { IsPrimary: true, ReplyFunction: not null }) { Item = body };
        return sample.ToSml().TrimEnd();
    }

    private static MessageSender SenderOf(SecsMessageInfo message) => message.Direction switch
    {
        SecsMessageDirection.HostToEquipment => MessageSender.Host,
        SecsMessageDirection.EquipmentToHost => MessageSender.Equipment,
        _ => MessageSender.Either,
    };

    private static SecsItem? Fill(SecsBodyStructure structure) => structure.Kind switch
    {
        SecsBodyNodeKind.HeaderOnly or SecsBodyNodeKind.Open => null,
        SecsBodyNodeKind.List => SecsItem.L([.. structure.Children.Select(child => Fill(child) ?? SecsItem.L())]),

        // One of what may come any number of times shows what it looks like.
        SecsBodyNodeKind.Repeat => SecsItem.L([.. structure.Children.Select(child => Fill(child) ?? SecsItem.L())]),
        SecsBodyNodeKind.Choice => structure.Children.Select(Fill).FirstOrDefault(item => item is not null),
        _ => Example(structure.ItemName),
    };

    private static SecsItem Example(string? name)
    {
        var format = name is not null && SecsCatalog.TryGetDataItem(name, out var item) && item!.Formats.Count > 0 ? item.Formats[0] : SecsFormat.ASCII;

        return format switch
        {
            SecsFormat.List => SecsItem.L(),
            SecsFormat.Binary => SecsItem.B(0),
            SecsFormat.Boolean => SecsItem.Boolean(false),
            SecsFormat.I1 => SecsItem.I1(0),
            SecsFormat.I2 => SecsItem.I2(0),
            SecsFormat.I4 => SecsItem.I4(0),
            SecsFormat.I8 => SecsItem.I8(0),
            SecsFormat.U1 => SecsItem.U1(0),
            SecsFormat.U2 => SecsItem.U2(0),
            SecsFormat.U4 => SecsItem.U4(0),
            SecsFormat.U8 => SecsItem.U8(0),
            SecsFormat.F4 => SecsItem.F4(0),
            SecsFormat.F8 => SecsItem.F8(0),
            _ => SecsItem.A(name ?? string.Empty),
        };
    }
}
