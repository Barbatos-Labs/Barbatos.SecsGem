// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>Which side sends a message.</summary>
public enum MessageSender
{
    /// <summary>The host.</summary>
    Host,

    /// <summary>The machine.</summary>
    Equipment,

    /// <summary>Either of them.</summary>
    Either,
}

/// <summary>A message that the standards have.</summary>
/// <param name="Stream">Its stream.</param>
/// <param name="Function">Its function.</param>
/// <param name="Name">What the standard calls it. It is not translated.</param>
/// <param name="Sender">Who sends it.</param>
/// <param name="IsPrimary">Whether it begins an exchange and does not answer one.</param>
/// <param name="Body">What is in it, in the notation of the catalogue.</param>
public sealed record MessageInfo(byte Stream, byte Function, string Name, MessageSender Sender, bool IsPrimary, string Body)
{
    /// <summary>Gets the short name, such as "S2F41".</summary>
    public string Key => $"S{Stream}F{Function}";
}

/// <summary>Knows the messages of the standards.</summary>
public interface IMessageCatalogue
{
    /// <summary>Gets them, in the order of their numbers.</summary>
    IReadOnlyList<MessageInfo> Messages { get; }

    /// <summary>Writes one with something in every place, for somebody to go on from.</summary>
    /// <returns>A message in SML that is as the catalogue has it.</returns>
    string Sample(MessageInfo message);
}
