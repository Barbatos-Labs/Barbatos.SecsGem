// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGemStudio.Presentation;

/// <summary>The words that Studio says, in the language that somebody chose.</summary>
public interface IStudioTexts
{
    /// <summary>Occurs when another language was chosen.</summary>
    event EventHandler? Changed;

    /// <summary>Gets or sets the language.</summary>
    CultureInfo Culture { get; set; }

    /// <summary>Gets the languages there are.</summary>
    IReadOnlyList<CultureInfo> Cultures { get; }

    /// <summary>Gets a text.</summary>
    /// <returns>The key itself, if there is none: that can be read, and nothing cannot.</returns>
    string this[string key] { get; }

    /// <summary>Gets a text, or null if there is none.</summary>
    string? Find(string key);

    /// <summary>Gets a text and puts values where it has their names in braces.</summary>
    string Fill(string key, params IEnumerable<(string Name, string Value)> values);
}
