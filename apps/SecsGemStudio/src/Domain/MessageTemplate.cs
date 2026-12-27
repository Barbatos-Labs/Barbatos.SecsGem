// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Domain;

/// <summary>A message somebody wrote down, to send it from a scenario.</summary>
public sealed record MessageTemplate
{
    /// <summary>Gets what names it.</summary>
    public required Id<MessageTemplate> Id { get; init; }

    /// <summary>Gets the message as SML.</summary>
    /// <remarks>
    /// Lines end in one way, whichever editor or system the text came from: it is a file of its own, and a file
    /// that differs in every line end is a change nobody made. The mark that some editors put in front of a
    /// text belongs to their file, and comes along when all of it is copied.
    /// </remarks>
    public required string Sml { get; init => field = value.TrimStart('\uFEFF').ReplaceLineEndings("\n"); }
}
