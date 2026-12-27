// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Presentation.Texts;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Editing;

/// <summary>The line that says why something was not done.</summary>
public sealed partial class Notice(IStudioTexts texts) : ObservableObject
{
    /// <summary>Gets what it says, or null.</summary>
    [ObservableProperty]
    public partial string? Text { get; private set; }

    /// <summary>Says why an edit was refused.</summary>
    public void Refused(Issue why) => Text = texts.Of(why);

    /// <summary>Says something by the key of its text.</summary>
    public void Say(string key, params IEnumerable<(string Name, string Value)> values) => Text = texts.Fill(key, values);

    /// <summary>Says nothing any more.</summary>
    public void Clear() => Text = null;
}
