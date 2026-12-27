// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Text.RegularExpressions;
using Barbatos.i18n;
using Barbatos.i18n.DependencyInjection;

namespace Barbatos.SecsGemStudio.Presentation.Texts;

/// <summary>Gets the texts from the files in <c>Locales</c>.</summary>
internal sealed partial class StudioTexts(ICompositeStringLocalizer localizer, ILocalizationCultureManager cultures) : IStudioTexts
{
    public event EventHandler? Changed;

    public CultureInfo Culture
    {
        get => cultures.GetCulture();
        set
        {
            // Told from here, and not from the notifier of the package: that one is for the whole process, on
            // whichever thread somebody changed a language on.
            cultures.SetCulture(value);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public IReadOnlyList<CultureInfo> Cultures => [.. cultures.GetSupportedCultures()];

    public string this[string key] => localizer[key].Value;

    public string? Find(string key) => localizer[key] is { ResourceNotFound: false } found ? found.Value : null;

    public string Fill(string key, params IEnumerable<(string Name, string Value)> values)
    {
        var known = values.ToDictionary(value => value.Name, value => value.Value, StringComparer.Ordinal);
        return Braces().Replace(this[key], match => known.GetValueOrDefault(match.Groups[1].Value, match.Value));
    }

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Braces();
}
