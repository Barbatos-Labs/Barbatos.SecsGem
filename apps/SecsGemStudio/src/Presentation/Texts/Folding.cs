// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Text;

namespace Barbatos.SecsGemStudio.Presentation.Texts;

/// <summary>Finds text whatever marks somebody types: "ket noi" finds "Kết nối".</summary>
internal static class Folding
{
    /// <summary>Tells whether every word of what somebody typed is in one of the texts.</summary>
    public static bool Matches(string typed, params ReadOnlySpan<string> texts)
    {
        var all = Fold(string.Join('\n', texts));
        return Fold(typed).Split(' ', StringSplitOptions.RemoveEmptyEntries).All(word => all.Contains(word, StringComparison.Ordinal));
    }

    /// <summary>Leaves out the marks and makes the letters small.</summary>
    public static string Fold(string text)
    {
        var folded = new StringBuilder(text.Length);

        foreach (var letter in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)
            {
                folded.Append(letter is 'đ' or 'Đ' ? 'd' : char.ToLowerInvariant(letter));
            }
        }

        return folded.ToString();
    }
}
