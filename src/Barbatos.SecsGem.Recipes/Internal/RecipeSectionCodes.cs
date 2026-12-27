// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Recipes;

/// <summary>What each <c>RCPSECCODE</c> covers.</summary>
internal static class RecipeSectionCodes
{
    internal static bool HasGeneric(this RecipeSectionCode sections) => ((byte)sections & 1) != 0;

    internal static bool HasBody(this RecipeSectionCode sections) => ((byte)sections & 2) != 0;

    internal static bool HasAgents(this RecipeSectionCode sections) => ((byte)sections & 12) != 0;

    internal static bool HasOneAgent(this RecipeSectionCode sections) => ((byte)sections & 8) != 0;
}
