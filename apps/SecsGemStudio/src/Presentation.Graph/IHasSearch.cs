// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>A part of the window with a field in which somebody looks for something in it.</summary>
public interface IHasSearch
{
    /// <summary>Puts the keyboard into that field.</summary>
    void BeginSearch();
}
