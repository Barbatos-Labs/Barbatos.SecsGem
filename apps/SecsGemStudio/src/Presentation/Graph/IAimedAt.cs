// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>Something on the canvas that takes what somebody drags: a step, a line, a port or a frame.</summary>
public interface IAimedAt
{
    /// <summary>Gets or sets a value indicating whether somebody holds something over it that it would take.</summary>
    bool IsAimedAt { get; set; }
}
