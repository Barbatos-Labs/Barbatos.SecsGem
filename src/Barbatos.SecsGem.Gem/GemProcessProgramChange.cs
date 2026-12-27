// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <summary><c>PPChangeStatus</c> - what an operator did to a process program.</summary>
public enum GemProcessProgramChange : byte
{
    /// <summary>There is a new one.</summary>
    Created = 1,

    /// <summary>One that was there says something else.</summary>
    Edited = 2,

    /// <summary>It is gone.</summary>
    Deleted = 3,
}
