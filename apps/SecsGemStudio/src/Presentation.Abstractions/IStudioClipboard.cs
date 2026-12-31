// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Presentation;

/// <summary>What somebody takes along to another program.</summary>
public interface IStudioClipboard
{
    /// <summary>Puts a text there.</summary>
    /// <returns>Whether it is there now. Another program may be holding it.</returns>
    bool Put(string text);
}
