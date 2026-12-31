// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Media;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>Finds what an element is in.</summary>
internal static class Around
{
    /// <summary>Gives the element and all that it is in, from the inside out.</summary>
    public static IEnumerable<DependencyObject> Of(object? element)
    {
        // A piece of a text is in the tree of the texts and in no other.
        for (var at = element as DependencyObject; at is not null; at = at is Visual ? VisualTreeHelper.GetParent(at) : LogicalTreeHelper.GetParent(at))
        {
            yield return at;
        }
    }
}
